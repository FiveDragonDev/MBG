# Simulation

[Documentation](../README.md) | [World](ecs.md) | [System examples](ecs-systems.md)

A simulation session combines a `World`, a clock and an ordered set of systems.
`SimulationHost.Update()` samples elapsed time, executes the available fixed ticks,
then invokes frame callbacks once. A call may execute zero or multiple ticks.

## Choose an entry point

| Task | API / guide |
| --- | --- |
| Store state without scheduling | [World](ecs.md) |
| Process matching component columns | [Queries](queries.md) |
| Run custom fixed-step logic | `ITickSystem`; [complete example](ecs-systems.md#complete-example) |
| Read state once per application frame | `IFrameSystem`; [interpolation](systems.md#interpolation-between-completed-states) |
| Create/remove entities during a tick | `context.Commands`; [deferred commands](commands.md) |
| Advance a controlled timeline | `ManualTimeSource`; example below |
| Use the supplied motion/contact systems | [Motion and collisions](../game/README.md) |

## Minimal controlled session

This complete example needs no window. The manual source starts at zero; each
20 ms advance supplies one tick at the default 50 Hz rate.

```csharp
using MBG.Engine.Runtime;
using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Sources;

ManualTimeSource source = new();
using var host = SimulationHost.CreateBuilder()
    .WithTimeSource(source)
    .WithTickRate(50)
    .AddSystem(new TickPrinter())
    .Build();

for (int i = 0; i < 3; i++)
{
    source.Advance(TimeSpan.FromMilliseconds(20));
    host.Update();
}

public sealed class TickPrinter : ITickSystem
{
    public void Tick(in TickSystemContext context)
    {
        Console.WriteLine($"Tick {context.Time.Tick}: {context.Time.Elapsed} s");
    }
}
```

For real-time execution, omit `WithTimeSource`. The builder creates an already
running stopwatch; call `host.Update()` from your application loop. The host
does not create a thread, pump window events or control frame pacing.

## Builder configuration

| Method | Meaning / default |
| --- | --- |
| `WithWorld(world)` | Use existing state; otherwise create a World, exposed as `host.World` |
| `WithTickRate(hz)` | Positive integer frequency; default 50 |
| `WithTimeSource(source)` | Use the supplied source as-is, without starting/resetting it |
| `WithPolicy(policy)` | Retain the mutable policy; default `MaxTicksPerFrame = 5` |
| `AddSystem(system)` | Register every tick/frame interface implemented by the instance |
| `Build()` | Assemble a session; does not initialize it |

After a successful build, the builder is consumed and the host owns its systems.
Populate entities before calling `Initialize()` or the first `Update()`. Explicit
initialization is optional. See [lifecycle](systems.md#session-ownership-and-lifecycle)
for ownership transfer, failure and disposal rules.

## Update sequence and visibility

```text
Update
  Initialize all systems once, if needed
  Sample time and cap the pending tick queue
  For each available tick:
    Consume one clock step
    Invoke every tick system in registration order
    Play back each system's command buffer in registration order
  Capture FrameTime
  Invoke every frame system in registration order
```

Existing-value writes are visible immediately to later tick systems. Structural
commands become visible only after all callbacks for that tick have returned.
The next tick, even within the same `Update`, sees those changes. Frame systems
see a live read-only World after completed ticks, not a component snapshot.

The default budget discards whole ticks above five per update and retains the
fractional remainder. Advancing ten seconds in one call therefore does not run
ten seconds of simulation. For controlled execution, advance one interval per
update or choose an appropriate policy. [Timing](timing.md) explains the queue,
high-water source sampling and fixed-point precision.

## Practical rules

- Register systems in data-flow order: producers before consumers. There is no
  automatic dependency sorting or parallel scheduling.
- Use `context.World` for existing values and `context.Commands` for structural
  requests. Capturing the unrestricted World does not bypass execution guards.
- Keep query spans within their iteration and access views within callbacks.
- Keep presentation interpolation separate from authoritative state.
- Treat failures as partial progress: consumed ticks and prior writes are not
  rolled back. [System examples and failure semantics](ecs-systems.md) describe
  which work survives and when deferred creation results are available.
- Run World and host operations on one thread. Use a fresh scheduler and fresh
  system instances for each session.

## Implementation

`SimulationHost` owns lifecycle and update coordination. `SimulationClock` converts
source deltas to ticks. `SequentialScheduler` owns phase ordering, per-system
command buffers and the playback barrier. `WorldExecution` coordinates structural
guards and query leases. See [Engine internals](structure.md) for storage,
migration and cache mechanics.
