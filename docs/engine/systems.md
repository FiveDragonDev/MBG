# Systems and scheduler

[Engine](README.md) | [Documentation index](../README.md) | [Complete ECS example](ecs-systems.md)

Use the session builder for normal setup: `AddSystem` registers every phase a
system implements. It uses `SequentialScheduler`, the supplied single-threaded
implementation of `IScheduler`, which executes each phase in registration order.
For manual scheduler setup, use `AddTickSystem` and `AddFrameSystem`; register a
dual-phase object in both lists to receive both callbacks.

## Building a session

This recipe assumes application-defined `MovementSystem`, `RenderSystem` and a
`renderer` service; import `MBG.Engine.Runtime`. For a self-contained executable,
use the [complete callback example](ecs-systems.md#complete-example).

```csharp
using var host = SimulationHost.CreateBuilder()
    .WithTickRate(50)
    .AddSystem(new MovementSystem())
    .AddSystem(new RenderSystem(renderer))
    .Build();
```

The builder creates a World, a sequential scheduler, a default policy (five ticks
per Update), and a running stopwatch source. Optional `WithWorld(world)`,
`WithTimeSource(source)` and `WithPolicy(policy)` supply existing objects.
The policy is retained by reference, allowing later budget changes. For tests use
`ManualTimeSource`; supplied sources are used as-is without Start or Reset.

`AddSystem` detects Tick and Frame interfaces automatically. Each phase runs in
insertion order; lifecycle runs once per instance, even for dual-phase systems.
Duplicate object identity and systems implementing neither phase are rejected.
Build only assembles the host: call Initialize explicitly or let Update initialize.

Ownership of registered systems transfers **only after successful Build**. A failed
Build does not initialize or dispose any system: the caller still owns them and may
correct configuration and retry, or dispose them. After success every builder method,
including a second Build, throws `InvalidOperationException`. Disposing the host
before Initialize still releases its systems. World, time source and external
services are not disposed by the host. Use low-level host constructors and
explicit scheduler registration for manual configuration.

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
Direct scheduler registration transfers ownership to the session; builder registration
transfers it only on successful Build. Use different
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
| `TickSystemContext` | `World: SystemWorld`, `Time: TickTime`, `Commands: CommandWriter`, `CreatedEntities: DeferredEntityResolver` |
| `FrameSystemContext` | `World: ReadOnlyWorld`, `Time: FrameTime` |

Tick systems modify component values through `context.World.Write<T>` or writable
query chunks and read through `Read<T>`. They record structural
changes through `CommandWriter`. The resolver exposes entity creation results
from the previous tick. Frame systems receive a live read-only world view and an
immutable clock snapshot. See [ECS integration](ecs-systems.md) for lifetimes,
failure behavior and a complete host setup.

The scheduler owns tick/frame guards, command cleanup and the playback barrier;
the host owns initialization guards and lifecycle state.

## Real-time integration

Use the builder's running default source, and invoke `host.Update()` from the
application's frame loop. The application controls frame rate, inter-frame waits
and loop termination. For controlled execution, use `ManualTimeSource`.

When composing windowing and simulation, pump and consume window events first,
update simulation, then acquire and render a frame. Keep `host.Update()` outside
the successful-acquisition branch if simulation should continue while no drawable
is available. A blocking `WaitEvents()` also pauses loop execution; elapsed source
time will be subject to the tick budget when updates resume.

See [clock documentation](timing.md) for tick limits and timing precision.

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
            _previous, _current, context.Time.InterpolationWeight);
    }
}
```

Use builder `AddSystem(instance)`, or register the same instance manually with both `AddTickSystem` and `AddFrameSystem`.
After multiple ticks in one frame, only the last state pair remains. A frame
without ticks changes only the interpolation factor. Rendering lags simulation by
up to one step; the render position is not written back to simulation state.

`DeltaTime` is narrowed to Q16.16 before multiplication. If accumulated error
matters, store state in a wider format and narrow at the rendering boundary.

Source: [scheduler and interfaces](../../modules/simulation/src/MBG.Engine/Scheduling).
