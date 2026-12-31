# Modules and dependencies

[Documentation index](../README.md)

## Repository layout

Production libraries live in `modules/<module>/src/<project>`, with their tests in
`modules/<module>/tests/<project>`. Module directories group related assemblies;
public namespaces retain the `MBG.*` project names.

| Module / directory | Projects | Responsibility |
| --- | --- | --- |
| [foundation](../../modules/foundation) | `MBG.Core`, `MBG.Core.Tests` | Shared numeric types and geometry |
| [simulation](../../modules/simulation) | `MBG.Engine`, `MBG.Game`, `MBG.Engine.Tests` | ECS, scheduling, simulation timing and gameplay systems |
| [platform](../../modules/platform) | `MBG.Platform` | Windowing contracts and GLFW implementation |
| [graphics](../../modules/graphics) | `MBG.Graphics`, `MBG.Graphics.Backend.OpenGL`, `MBG.Graphics.Tests`, `MBG.Graphics.Backend.OpenGL.Tests` | Rendering frontend, OpenGL backend and their tests |
| [apps](../../apps) | `MBG.App` | Application entry point |
| [examples](../../examples) | `MBG.Demo` | Runnable rendering example |

`MBG.slnx` includes all projects listed above. Documentation lives in `docs/`,
organized by API area; repository maintenance scripts live in `scripts/`.

Simulation depends on foundation. The graphics frontend is independent of
simulation and platform; its OpenGL backend depends on the frontend and platform.
Applications and examples compose the libraries through project references.

## Project references

Arrows point from dependencies to their consumers:

```mermaid
flowchart TB
    subgraph foundation
        Core["MBG.Core"]
        CoreTests["MBG.Core.Tests"]
    end
    subgraph simulation
        Engine["MBG.Engine"]
        EngineTests["MBG.Engine.<br />Tests"]
        Game["MBG.Game"]
    end
    subgraph platform
        Platform["MBG.Platform"]
    end
    subgraph graphics
        Graphics["MBG.Graphics"]
        GraphicsTests["MBG.Graphics.<br />Tests"]
        OpenGL["MBG.Graphics.<br />Backend.<br />OpenGL"]
        OpenGLTests["MBG.Graphics.<br />Backend.<br />OpenGL.<br />Tests"]
    end

    App["MBG.App"]
    Demo["MBG.Demo"]

    Core --> CoreTests & Engine
    Engine --> EngineTests & Game
    Game --> App & Demo
    Graphics --> GraphicsTests & OpenGL
    Platform --> OpenGL
    OpenGL --> OpenGLTests & Demo
```

All projects target `net11.0` with `ImplicitUsings` and `Nullable` enabled.
`MBG.Platform` uses preview language syntax. Platform and the OpenGL backend enable
unsafe code. Core, Engine, Game and Graphics declare no external package references.
The diagram shows all direct project references, including test projects.

| Project | External packages |
| --- | --- |
| `MBG.Core.Tests` | `Microsoft.NET.Test.Sdk` 17.14.1, `xunit` 2.9.3, `xunit.runner.visualstudio` 3.1.1 |
| `MBG.Engine.Tests` | `Microsoft.NET.Test.Sdk` 17.14.1, `xunit` 2.9.3, `xunit.runner.visualstudio` 3.1.1 |
| `MBG.Graphics.Tests`, `MBG.Graphics.Backend.OpenGL.Tests` | `Microsoft.NET.Test.Sdk` 17.14.1, `xunit` 2.9.3, `xunit.runner.visualstudio` 3.1.1 |
| `MBG.Platform` | `Hexa.NET.GLFW` 1.0.5 |
| `MBG.Graphics.Backend.OpenGL` | `OpenTK.Graphics` 4.9.4 |

## Implementation layout

| Directory | Contents |
| --- | --- |
| [Core/Mathematics](../../modules/foundation/src/MBG.Core/Mathematics) | Numeric representations, operations, vectors |
| [Core/Geometry](../../modules/foundation/src/MBG.Core/Geometry) | Primitives and internal `GeometryMath` |
| [Engine/Timing](../../modules/simulation/src/MBG.Engine/Timing) | Time sources, accumulator, tick contexts |
| [Engine/Runtime](../../modules/simulation/src/MBG.Engine/Runtime) | Host and execution settings |
| [Engine/Scheduling](../../modules/simulation/src/MBG.Engine/Scheduling) | Scheduler and system interfaces |
| [Engine/Ecs](../../modules/simulation/src/MBG.Engine/Ecs) | World, entity lifetimes, archetype storage, queries and commands |
| [Motion and physics](../../modules/simulation/src/MBG.Game) | Components, batched integration and pairwise contact resolution |
| [Graphics](../../modules/graphics/src/MBG.Graphics) | Resource ownership, pipeline descriptors and command recording |
| [OpenGL backend](../../modules/graphics/src/MBG.Graphics.Backend.OpenGL) | Native resource allocation, context access and rendering |
| [Platform/Windowing](../../modules/platform/src/MBG.Platform/Windowing) | Window interfaces, GLFW implementation and queued events |

`MBG.Game` provides position and velocity components, gravity and movement systems,
and an `AddPhysics` builder extension. See [motion and collisions](../game/README.md).
`MBG.App` has an empty entry point. `MBG.Demo` renders a textured quad and drains
window events without logging them; it does not parse command-line arguments. The repository contains
Core, Engine, Graphics and OpenGL logic test projects in their respective modules.

`MBG.Graphics` is independent of windowing and native graphics packages. Its device
owns graphics resources and delegates rendering through public backend contracts. Pipelines
are immutable resources with backend-owned implementations.
`MBG.Platform` supplies window lifecycle/events and a borrowed native GLFW handle.
Windows default to no client API. The OpenGL adapter configures GLFW hints during
application setup, makes contexts current, loads bindings and presents frames internally.
See [graphics backend contracts](graphics.md).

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
