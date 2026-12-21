# System Integration

> The examples below describe the pre-ECS contracts. For the current Tick/Frame
> signatures, playback order and a complete example, see [ECS systems](ecs-systems.md).

[Engine](README.md) | [Documentation index](../README.md)

`IScheduler` defines registration, tick, and frame operations. No implementation is provided. The minimal sequential implementation below requires a reference to `MBG.Engine`.

## Sequential scheduler

```csharp
using System;
using System.Collections.Generic;
using MBG.Engine.Runtime;
using MBG.Engine.Scheduling;
using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;

ManualTimeSource source = new();
SequentialScheduler scheduler = new();
scheduler.Add(new LoggingSystem());

SimulationPolice policy = new() { MaxTicksPerFrame = 5 };
SimulationHost host = new(policy, TickRate.Default, source, scheduler);

host.Update(); // Frame only: time has not advanced.
source.Advance(TimeSpan.FromMilliseconds(25));
host.Update(); // One tick, then a frame.

sealed class SequentialScheduler : IScheduler
{
    private readonly List<ISystem> _systems = [];

    public void Add(ISystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        _systems.Add(system);
    }

    public void RunTick(in TickContext ctx)
    {
        foreach (var system in _systems)
            if (system is ITickSystem tickSystem)
                tickSystem.Tick(ctx);
    }

    public void RunFrame(in IClock clock)
    {
        foreach (var system in _systems)
            if (system is IFrameSystem frameSystem)
                frameSystem.Frame(clock);
    }
}

sealed class LoggingSystem : ITickSystem, IFrameSystem
{
    public void Tick(in TickContext ctx) =>
        Console.WriteLine($"Tick {ctx.Tick}, step {ctx.DeltaTime.ToDouble():F6} s");

    public void Frame(in IClock clock) =>
        Console.WriteLine($"Frame: tick {clock.Current.Tick}, alpha {clock.Current.Alpha.ToDouble():F3}");
}
```

This executes two frames and one tick. At 50 Hz, 25 ms yields one complete 20 ms step and approximately 5 ms of interpolation remainder. Exactly 20 ms also produces one tick: its `Fixed64` conversion matches `TickRate.DeltaTime`.

## System contracts

- `ISystem` — system marker interface.
- `ITickSystem.Tick(in TickContext)` — simulation state update.
- `IFrameSystem.Frame(in IClock)` — per-frame work with access to current time.
- One object can implement both interfaces, as `LoggingSystem` does above.

This scheduler invokes systems in registration order; `IScheduler` does not guarantee that order. Register systems before execution: modifying the list during `foreach` is unsupported.

## Real-time integration

Replace `ManualTimeSource` with `StopwatchTimeSource`, call `Start()`, and call `host.Update()` from the application's frame loop. The application controls frame rate, inter-frame waits, and loop termination.

See [engine documentation](README.md) for pause behavior, tick limits, and timing precision.

## Interpolation between completed states

In `Tick`, save the previous position before updating the current position. In `Frame`, compute a separate render position. Register this class with the scheduler above:

```csharp
using MBG.Core.Mathematics.Vectors;
using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Ticks;

sealed class MovementSystem : ITickSystem, IFrameSystem
{
    public Vec2Fix32 RenderPosition { get; private set; }

    private Vec2Fix32 _previous;
    private Vec2Fix32 _current;
    
    private readonly Vec2Fix32 _velocity = Vec2Fix32.FromInt32(3, 0);

    public void Tick(in TickContext ctx)
    {
        _previous = _current;
        _current += _velocity * ctx.DeltaTime.ToFixed32();
    }

    public void Frame(in IClock clock)
    {
        RenderPosition = Vec2Fix32.Lerp(
            _previous, _current, clock.Current.Alpha.ToFixed32());
    }
}
```

After multiple ticks in one frame, only the last state pair remains. A frame without ticks changes only the interpolation factor. This renders state with up to one step of latency; `RenderPosition` is not written back to `_current`.

`DeltaTime` is narrowed to Q16.16 before multiplication. If accumulated error matters, store state in a wider format and narrow at the rendering boundary. Widening an already rounded result cannot restore precision.
