# Systems and scheduler

[Engine](README.md) | [Documentation index](../README.md) | [Complete ECS example](ecs-systems.md)

`SequentialScheduler` is the supplied single-threaded implementation of
`IScheduler`. Register tick systems with `AddTickSystem` and frame systems with
`AddFrameSystem`. Each list executes in registration order. An object implementing
both interfaces must be registered in both lists to receive both callbacks.

## Contracts

```csharp
void Initialize(in SystemInitializationContext context);
void Tick(in TickSystemContext context);
void Frame(in FrameSystemContext context);
void Dispose();
```

`ITickSystem` and `IFrameSystem` inherit `IGameSystem : IDisposable`. Initialize
and Dispose have empty default interface implementations: no base class is needed.

## Session ownership and lifecycle

One `SimulationHost` session has one World and one set of system instances.
Registering a system transfers its ownership to the session. Use different
instances and a different scheduler for each session; a scheduler cannot be attached
to a second host. Its phase execution API is internal and takes no World argument.
`IScheduler` exposes registration publicly; implementing execution policies is
currently an engine-internal extension point.

Populate the World before starting the session. Pass external services through
system constructors; there is no service locator. Use `using SimulationHost host =
new(...)` and optionally call `host.Initialize()` explicitly. Otherwise the first
Update initializes **all** systems before advancing the clock, even with zero ticks.
The host does not clear the World (including a caller-supplied World) and does not
dispose services injected into systems. Systems should release only their own resources.

Initialization runs in first-registration order, once per object identity. A dual
Tick/Frame object is registered in both phases but initialized and disposed once.
Duplicate registration in the same phase throws `ArgumentException`. Registration
closes when initialization begins, or on disposal before initialization.

`SystemInitializationContext.World` is a `SystemWorld`: it permits reading and
writing existing values and querying chunks. `context.PrepareQuery(description)`
compiles and warms the world-local query cache without iteration. It exposes neither
unrestricted World nor structural commands. Initialization has the same structural
guard as tick/frame execution, including captured World references. Dispose manual
enumerators and do not retain writable access beyond callbacks.

No Tick/Frame runs until every Initialize succeeds. A successful repeated Initialize
is a no-op. On failure the host first disposes successfully initialized instances in
reverse order, then all remaining instances in reverse registration order, including
the failing instance and those never initialized. Systems must support Dispose after
partial or absent initialization. Value changes are not rolled back. If cleanup
succeeds the original exception is rethrown; otherwise an `AggregateException`
contains the original exception first, followed by cleanup errors.

Normal Dispose attempts every instance in reverse registration order and reports
all errors in an `AggregateException`. No instance is disposed twice, including after
cleanup failure. Repeated Dispose is a no-op. Update/Initialize after disposal throw
`ObjectDisposedException`; after initialization failure they throw
`InvalidOperationException`. Reentrant Initialize/Update/Dispose from any callback
throw `InvalidOperationException`. Dispose runs outside the system execution phase;
external active query iteration rejects initialization, update and disposal before
they start. Execution guards are released in finally on callback failure.

Access views are in `MBG.Engine.Ecs.Access`, commands in
`MBG.Engine.Ecs.Commands`, and the resolver in
`MBG.Engine.Ecs.Commands.Deferred`. System interfaces are in
`MBG.Engine.Scheduling.Systems`; time values are in `MBG.Engine.Timing.Ticks`.

All three contexts are `readonly struct` values in `MBG.Engine.Scheduling.Systems`,
passed by `in` without a separate heap allocation per callback.

| Context | Properties |
| --- | --- |
| `SystemInitializationContext` | `World: SystemWorld`; `PrepareQuery(QueryDescription)` |
| `TickSystemContext` | `World: SystemWorld`, `Time: TickContext`, `Commands: CommandWriter`, `CreatedEntities: DeferredEntityResolver` |
| `FrameSystemContext` | `World: ReadOnlyWorld`, `Time: ClockSnapshot` |

Tick systems modify component values through `context.World.Write<T>` or writable
query chunks and read through `Read<T>`. They record structural
changes through `CommandWriter`. The resolver exposes entity creation results
from the previous tick. Frame systems receive a live read-only world view and an
immutable clock snapshot. See [ECS integration](ecs-systems.md) for lifetimes,
failure behavior and a complete host setup.

The scheduler owns tick/frame guards, command cleanup and the playback barrier;
the host owns initialization guards and lifecycle state.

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
