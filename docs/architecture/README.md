# Dependencies

[Documentation index](../README.md)

## Project references

An arrow points from a project to a project it references directly:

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

    CoreTests & CoreBenchmarks --> Core
    Engine --> Core
    EngineTests --> Engine
    Game --> Core & Engine
    App & Demo --> Core & Engine & Game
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
| [Engine/Ecs](../../src/MBG.Engine/Ecs) | World, entity lifetimes, archetype storage, queries and commands |

`MBG.Game` provides position and velocity components, gravity and movement systems,
and an `AddPhysics` builder extension. See the [game module guide](../game/README.md).
`MBG.Game.Tests` references Game and uses the same test packages as Engine.Tests.
`MBG.App` has an empty entry point. `MBG.Demo` prints a falling body's state.

## Execution chain

```text
SimulationHost.Update()
+-- Initialize all owned systems once (if needed)
+-- SimulationClock.AdvanceClamped(MaxTicksPerFrame)
|   +-- ITimeSource.Elapsed
|       +-- Calculate delta → Accumulator → Tick queue
+-- while (TryStep(out ctx))
|   +-- IScheduler.RunTick(ctx) [internal, session-bound World]
|       +-- SequentialScheduler: tick systems in registration order
|       +-- Playback per-registration command buffers in order
+-- SimulationClock.GetSnapshot()
+-- IScheduler.RunFrame(snapshot) [internal]
```

The host owns `SimulationClock` and exposes it as `IClock`, with `Current` and
`GetSnapshot()` returning `TickTime` and `FrameTime` respectively. The builder
assembles a sequential session with a running default source, or accepts an explicit
source unchanged. It accepts an existing `World` or creates one, exposed as
`host.World`. The scheduler owns system-phase restrictions, command cleanup and
the playback barrier. See [source layout](../engine/structure.md) for ECS boundaries.

Details: [clock state](../engine/README.md), [system contracts](../engine/systems.md).
