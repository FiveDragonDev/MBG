# Dependencies

[Documentation index](../README.md)

## Project references

An arrow denotes a `ProjectReference`:

```mermaid
flowchart TB
    Core["MBG.Core"]
    CoreTests["MBG.Core.Tests"]
    CoreBenchmarks["MBG.Core.<br/>Benchmarks"]

    Engine["MBG.Engine"]
    EngineTests["MBG.Engine.<br/>Tests"]

    Game["MBG.Game"]

    App["MBG.App"]
    Demo["MBG.Demo"]

    Core --> CoreTests & Engine & CoreBenchmarks
    Engine --> EngineTests & Game
    Game --> App & Demo
```

All projects target `net11.0` with `ImplicitUsings` and `Nullable` enabled. `MBG.Core` and `MBG.Engine` have no external package dependencies.

| Project | External packages |
| --- | --- |
| `MBG.Core.Tests` | `Microsoft.NET.Test.Sdk` 17.14.1, `xunit` 2.9.3, `xunit.runner.visualstudio` 3.1.1 |
| `MBG.Core.Benchmarks` | `BenchmarkDotNet` 0.15.8 |
| `MBG.Engine.Tests` | `Microsoft.NET.Test.Sdk` 17.14.1, `xunit` 2.9.3, `xunit.runner.visualstudio` 3.1.1 |

## Implementation layout

| Directory | Contents |
| --- | --- |
| [Core/Mathematics](../../src/MBG.Core/Mathematics) | Numeric representations, operations, vectors |
| [Core/Geometry](../../src/MBG.Core/Geometry) | Primitives and internal `GeometryMath` |
| [Engine/Timing](../../src/MBG.Engine/Timing) | Time sources, accumulator, tick contexts |
| [Engine/Runtime](../../src/MBG.Engine/Runtime) | Host and execution settings |
| [Engine/Scheduling](../../src/MBG.Engine/Scheduling) | Scheduler and system interfaces |

`MBG.Game` has no implementation; the `MBG.App` and `MBG.Demo` entry points are empty.

## Execution chain

```text
SimulationHost.Update()
+-- if (!IsSimulationPaused)
|   +-- SimulationClock.AdvanceClamped(MaxTicksPerFrame)
|   |   +-- ITimeSource.Elapsed
|   |       +-- Calculate delta → Accumulator → Tick queue
|   +-- while (TryStep(out ctx))
|       +-- IScheduler.RunTick(ctx)
+-- IScheduler.RunFrame(clock)
```

The host owns `SimulationClock` and exposes it as `IClock`. `IClock` exposes only `Current`. The constructor accepts the time source, settings, and scheduler; the scheduler implementation defines system order.

Details: [clock state](../engine/README.md), [system contracts](../engine/systems.md).
