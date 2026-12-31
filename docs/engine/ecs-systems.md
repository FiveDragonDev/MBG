# ECS systems and fixed ticks

[Engine](README.md) | [ECS world](ecs.md) | [Systems and interpolation](systems.md)

Build a session with `SimulationHost.CreateBuilder()`: supply a World with
`WithWorld(world)` or let the builder create one, available through `host.World`.
The clock accumulates time, World stores state, and the scheduler invokes systems
and plays back commands. Low-level constructors support explicit scheduler wiring.

Host owns system lifetimes. See [lifecycle and ownership](systems.md#session-ownership-and-lifecycle)
for initialization, cleanup errors and registration rules. Each session requires its
own scheduler and system instances.

Systems implement these callbacks:

- `ITickSystem.Tick(in TickSystemContext context)`
- `IFrameSystem.Frame(in FrameSystemContext context)`

Both contexts are readonly structs with no separate heap allocation per invocation.
Tick exposes `World: SystemWorld`, `Time: TickTime`, `Commands: CommandWriter`
and `CreatedEntities: DeferredEntityResolver`. Frame exposes `World: ReadOnlyWorld`
and `Time: FrameTime`, with real frame delta, interpolation alpha and simulation time.

SequentialScheduler invokes systems in registration order. Register systems before
execution. For each fixed tick Scheduler invokes **all tick systems, then Playback**
of each registration's independent command buffer, in registration order.
Value writes are immediately visible to later tick systems. Structural commands
are invisible until the end of that tick, then visible to the next tick and frame.
After zero or more ticks Host invokes frame systems once with a `FrameSystemContext`.
The host currently has no pause setting; see [clock behavior](README.md).

World rejects structural operations and Playback during initialization and both system phases,
including calls through separately captured World references. Query leases remain
an additional restriction. Systems must dispose manual enumerators and must not
retain writable access or the command writer for use outside Tick. Frame receives
only a read-only live view; it may update its own render/UI state. This is an API
contract for cooperating single-threaded systems, not a sandbox for arbitrary code.

Tick exceptions discard pending commands and propagate; prior value writes and
the clock step are not rolled back. Playback failure retains its already applied
prefix under the CommandBuffer contract and skips the frame for that Update.
Scheduler releases system-phase restrictions in finally and rejects recursive
execution through the host. Registration closes at initialization; Host rejects
reentrant Initialize, Update and Dispose.

If a frame callback throws, later frame systems are skipped and the exception
propagates. Completed ticks, playback and earlier frame-side effects remain applied.
Unlike initialization failure, a Tick, playback or Frame failure does not permanently
fail the host: a later `Update()` may run again.

## Access lifetimes

| Value or access | Lifetime and usage |
| --- | --- |
| `QueryDescription` | Immutable and world-independent; safe to keep in a static field and share between worlds |
| Query enumerable | Retains a world-local compiled query; repeated traversal sees current storage |
| Query enumerator | Holds a structural guard until disposed, even after `MoveNext()` returns false; prefer `foreach` and do not copy active enumerators |
| Query chunk, span or ref | Use only during the active iteration; returned spans and refs cannot be revoked |
| World component ref or entity location | Expires on structural change |
| System access view or command writer | Use within its callback; do not retain for later execution |
| Frame world view | Live read-only access, not a snapshot of component values |
| `DeferredEntity` command target | Valid only in the command buffer and recording batch that issued it |
| `DeferredEntityResolver` | Exposes the previous tick's creations during the next tick; expires when tick callbacks finish, including on failure |
| Resolved `EntityHandle` | Can be retained; check `IsAlive` before using it |

See [World access and queries](ecs.md#access-and-queries) for query contracts and
[session ownership](systems.md#session-ownership-and-lifecycle) for host and system lifetimes.

## Deferred creation across ticks

Each tick registration has a separate command buffer for the session's World. The `CommandWriter`
allows recording only: systems cannot call Playback, Clear or Resolve through it.
Keep a `DeferredEntity` ticket returned by `context.Commands.Create(...)` and use
`context.CreatedEntities.TryResolve(ticket, out var entity)` during the next tick to obtain its
handle. All tick systems share the previous playback's creation results, including
results from other registrations. Check `context.World.IsAlive(entity)` separately.

A ticket can be used as a command target only in the buffer and batch that created
it. To refer to a previous tick's creation or another registration's entity,
resolve the ticket and record commands against the resulting `EntityHandle`.
Results are invalidated after all tick callbacks finish, even if a callback throws.
A tick that records a creation cannot resolve that creation before playback.

Playback failures preserve already applied operations and collect successful
creation results from the failing buffer as well as earlier buffers. Later
buffers are discarded. Every buffer is cleared after the tick; the scheduler's
shared results remain available to the next tick. Clock steps and prior component
writes are not rolled back when an update fails.

## Complete example

The host integration is covered by
[SimulationHostTests.cs](../../modules/simulation/tests/MBG.Engine.Tests/Runtime/SimulationHostTests.cs).

```csharp
using MBG.Core.Mathematics.FixedPoint;
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Access;
using MBG.Engine.Ecs.Commands;
using MBG.Engine.Ecs.Commands.Deferred;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Ecs.Entities;
using MBG.Engine.Runtime;
using MBG.Engine.Scheduling;
using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;

World world = new();
EntityHandle entity = world.Create(new Position(), new Velocity { X = Fixed64.One });

PositionFrameSystem frame = new(entity);
ManualTimeSource source = new();
using var host = SimulationHost.CreateBuilder()
    .WithWorld(world)
    .WithTickRate(50)
    .WithTimeSource(source)
    .AddSystem(new MovementSystem())
    .AddSystem(frame)
    .Build();
host.Initialize(); // Optional: the first Update also initializes all systems.

source.Advance(TimeSpan.FromMilliseconds(20));
host.Update(); // One 50-Hz tick, playback, then one frame.
if (frame.RenderPosition != host.Rate.DeltaTime)
    throw new InvalidOperationException("Movement was not observed by the frame system.");

public struct Position { public Fixed64 X; }
public struct Velocity { public Fixed64 X; }

public sealed class MovementSystem : ITickSystem
{
    public void Tick(in TickSystemContext context)
    {
        foreach (var chunk in context.World.Query<Position, Velocity>())
        {
            var positions = chunk.Write<Position>();
            var velocities = chunk.Read<Velocity>();
            for (int i = 0; i < chunk.Count; i++)
                positions[i].X += velocities[i].X * context.Time.DeltaTime;
        }
    }
}

public sealed class PositionFrameSystem(EntityHandle entity) : IFrameSystem
{
    public Fixed64 RenderPosition { get; private set; }
    public void Frame(in FrameSystemContext context)
    {
        RenderPosition = context.World.Read<Position>(entity).X;
    }
}
```

## Deferred creation in a system

With the `Position` and `Velocity` types above, register this system with
`AddSystem(new SpawnSystem())`. The first tick records creation; the next tick
resolves it, even when both ticks run in the same Update:

```csharp
public sealed class SpawnSystem : ITickSystem
{
    private DeferredEntity _pending;
    private bool _requested;
    public EntityHandle Spawned { get; private set; }

    public void Tick(in TickSystemContext context)
    {
        if (!_requested)
        {
            _pending = context.Commands.Create(
                new Position(), new Velocity { X = Fixed64.One });
            _requested = true;
        }
        else if (context.CreatedEntities.TryResolve(_pending, out var entity) &&
                 context.World.IsAlive(entity))
        {
            Spawned = entity;
        }
    }
}
```

Keep the resolved handle rather than the resolver. A failed tick can discard the
creation request; applications that need retries must define their own retry policy.
