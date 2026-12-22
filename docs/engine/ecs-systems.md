# ECS systems and fixed ticks

[Engine](README.md) | [ECS world](ecs.md) | [Systems and interpolation](systems.md)

SimulationHost accepts World as the first constructor argument. The original
constructor remains available and creates a World exposed by host.World.
Clock owns time accumulation, Scheduler owns system invocation order, World owns
state, and Scheduler owns the structural playback barrier and system-phase guards.

Host owns system lifetimes. See [lifecycle and ownership](systems.md#session-ownership-and-lifecycle)
for initialization, cleanup errors and registration rules. Each session requires its
own scheduler and system instances.

Contracts retain the existing Tick/Frame names:

- `ITickSystem.Tick(in TickSystemContext context)`
- `IFrameSystem.Frame(in FrameSystemContext context)`

Both contexts are readonly structs with no separate heap allocation per invocation.
Tick exposes `World: SystemWorld`, `Time: TickContext`, `Commands: CommandWriter`
and `CreatedEntities: DeferredEntityResolver`. Frame exposes `World: ReadOnlyWorld`
and `Time: ClockSnapshot`. The existing time types are reused.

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
[SimulationHostTests.cs](../../tests/MBG.Engine.Tests/Runtime/SimulationHostTests.cs).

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
EntityHandle entity = world.Create();
world.Add(entity, new Position());
world.Add(entity, new Velocity { X = Fixed64.One });

SequentialScheduler scheduler = new();
scheduler.AddTickSystem(new MovementSystem());
PositionFrameSystem frame = new(entity);
scheduler.AddFrameSystem(frame);
ManualTimeSource source = new();
using SimulationHost host = new(world, new SimulationPolicy(), TickRate.Default, source, scheduler);
host.Initialize(); // Optional: the first Update also initializes all systems.

source.Advance(TimeSpan.FromMilliseconds(20));
host.Update(); // One 50-Hz tick, playback, then one frame.
if (frame.RenderPosition != TickRate.Default.DeltaTime)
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
