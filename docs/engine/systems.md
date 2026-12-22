# Systems and scheduler

[Engine](README.md) | [Documentation index](../README.md) | [Complete ECS example](ecs-systems.md)

`SequentialScheduler` is the supplied single-threaded implementation of
`IScheduler`. Register tick systems with `AddTickSystem` and frame systems with
`AddFrameSystem`. Each list executes in registration order. An object implementing
both interfaces must be registered in both lists to receive both callbacks.

## Contracts

```csharp
void Tick(in TickSystemContext context);
void Frame(in FrameSystemContext context);
```

Access views are in `MBG.Engine.Ecs.Access`, commands in
`MBG.Engine.Ecs.Commands`, and the resolver in
`MBG.Engine.Ecs.Commands.Deferred`. System interfaces are in
`MBG.Engine.Scheduling.Systems`; time values are in `MBG.Engine.Timing.Ticks`.

Both contexts are `readonly struct` values in `MBG.Engine.Scheduling.Systems`,
passed by `in` without a separate heap allocation per callback.

| Context | Properties |
| --- | --- |
| `TickSystemContext` | `World: SystemWorld`, `Time: TickContext`, `Commands: CommandWriter`, `CreatedEntities: DeferredEntityResolver` |
| `FrameSystemContext` | `World: ReadOnlyWorld`, `Time: ClockSnapshot` |

Tick systems modify component values through `context.World.Write<T>` or writable
query chunks and read through `Read<T>`. They record structural
changes through `CommandWriter`. The resolver exposes entity creation results
from the previous tick. Frame systems receive a live read-only world view and an
immutable clock snapshot. See [ECS integration](ecs-systems.md) for lifetimes,
failure behavior and a complete host setup.

Registration during execution and recursive scheduler calls throw
`InvalidOperationException`. A custom `IScheduler` owns the world system phase,
command cleanup and playback barrier; `SimulationHost` delegates those operations
to it.

## Real-time integration

Use `StopwatchTimeSource`, call `Start()`, and invoke `host.Update()` from the
application's frame loop. The application controls frame rate, inter-frame waits
and loop termination. For controlled execution, use `ManualTimeSource`.

See [clock documentation](README.md) for tick limits and timing precision.

## Interpolation between completed states

Save the previous state in `Tick`, then compute a separate render state in
`Frame`. This minimal system keeps its own state; an ECS implementation can store
the previous/current pair in components instead.

```csharp
using MBG.Core.Mathematics.Vectors;
using MBG.Engine.Ecs.Access;
using MBG.Engine.Ecs.Commands;
using MBG.Engine.Ecs.Commands.Deferred;
using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Ticks;

sealed class InterpolatedMovementSystem : ITickSystem, IFrameSystem
{
    public Vec2Fix32 RenderPosition { get; private set; }

    private Vec2Fix32 _previous;
    private Vec2Fix32 _current;
    private readonly Vec2Fix32 _velocity = Vec2Fix32.FromInt32(3, 0);

    public void Tick(in TickSystemContext context)
    {
        _previous = _current;
        _current += _velocity * context.Time.DeltaTime.ToFixed32();
    }

    public void Frame(in FrameSystemContext context)
    {
        RenderPosition = Vec2Fix32.Lerp(
            _previous, _current, context.Time.Current.Alpha.ToFixed32());
    }
}
```

Register the same instance with both `AddTickSystem` and `AddFrameSystem`.
After multiple ticks in one frame, only the last state pair remains. A frame
without ticks changes only the interpolation factor. Rendering lags simulation by
up to one step; the render position is not written back to simulation state.

`DeltaTime` is narrowed to Q16.16 before multiplication. If accumulated error
matters, store state in a wider format and narrow at the rendering boundary.

Source: [scheduler and interfaces](../../src/MBG.Engine/Scheduling).
