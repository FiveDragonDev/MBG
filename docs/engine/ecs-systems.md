# ECS systems and fixed ticks

SimulationHost accepts World as the first constructor argument. The original
constructor remains available and creates a World exposed by host.World.
Clock owns time accumulation, Scheduler owns system invocation order, World owns
state, and Host owns the structural playback barrier.

Contracts retain the existing Tick/Frame names:

- ITickSystem.Tick(ReadOnlyWorld, WorldAccess, in TickContext, CommandBuffer)
- IFrameSystem.Frame(ReadOnlyWorld, in ClockSnapshot)

SequentialScheduler invokes systems in registration order. Register systems before
execution. For each fixed tick Host invokes **all tick systems, then Playback**.
Value writes are immediately visible to later tick systems. Structural commands
are invisible until the end of that tick, then visible to the next tick and frame.
After zero or more ticks Host invokes frame systems once, including while paused.
The existing clock accumulation, clamping and pause behavior are unchanged.

World rejects structural operations and Playback during both system phases,
including calls through separately captured World references. Query leases remain
an additional restriction. Systems must dispose manual enumerators and must not
retain writable access or the command buffer for use outside Tick. Frame receives
only a read-only live view; it may update its own render/UI state. This is an API
contract for cooperating single-threaded systems, not a sandbox for arbitrary code.

Tick exceptions discard pending commands and propagate; prior value writes and
the clock step are not rolled back. Playback failure retains its already applied
prefix under the CommandBuffer contract and skips the frame for that Update.
Host releases system-phase restrictions in finally and rejects recursive Update.
Results from deferred creation remain resolvable until the next tick clears the
buffer. The barrier is outside Scheduler, allowing later phase-based scheduling
without changing Clock.

## Complete example

The executable equivalent is covered by Runtime/SimulationHostTests.cs.

```csharp
using MBG.Core.Mathematics.FixedPoint;
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Commands;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Entities;
using MBG.Engine.Runtime;
using MBG.Engine.Scheduling;
using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;

World world = new();
EntityHandle entity = world.CreateEntity();
world.Add(entity, new Position());
world.Add(entity, new Velocity { X = Fixed64.One });
Query moving = world.CreateQueryBuilder()
    .WithAll<Position>().WithAll<Velocity>().Build();

SequentialScheduler scheduler = new();
scheduler.AddTickSystem(new MovementSystem(moving));
PositionFrameSystem frame = new(entity);
scheduler.AddFrameSystem(frame);
ManualTimeSource source = new();
SimulationHost host = new(world, new SimulationPolice(), TickRate.Default, source, scheduler);

source.Advance(TimeSpan.FromMilliseconds(20));
host.Update(); // One 50-Hz tick, playback, then one frame.
if (frame.RenderPosition != TickRate.Default.DeltaTime)
    throw new InvalidOperationException("Movement was not observed by the frame system.");

public struct Position { public Fixed64 X; }
public struct Velocity { public Fixed64 X; }

public sealed class MovementSystem(Query moving) : ITickSystem
{
    public void Tick(ReadOnlyWorld world, WorldAccess access, in TickContext ctx, CommandBuffer commands)
    {
        foreach (var chunk in access.Query(moving))
        {
            var positions = chunk.Get<Position>();
            var velocities = chunk.Read<Velocity>();
            for (int i = 0; i < chunk.Count; i++)
                positions[i].X += velocities[i].X * ctx.DeltaTime;
        }
    }
}

public sealed class PositionFrameSystem(EntityHandle entity) : IFrameSystem
{
    public Fixed64 RenderPosition { get; private set; }
    public void Frame(ReadOnlyWorld world, in ClockSnapshot clock)
    {
        RenderPosition = world.Get<Position>(entity).X;
    }
}
```
