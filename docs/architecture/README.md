# Modules and dependencies

[Documentation](../README.md) | [Build and run](../getting-started.md)

## Repository layout

Each module groups production projects under `src/` and test projects under
`tests/`. `MBG.slnx` includes the production, application, example and test projects.

| Module | Project | Responsibility |
| --- | --- | --- |
| `foundation` | `MBG.Core` | Numeric types, batch arithmetic and geometric queries |
| `simulation` | `MBG.Engine` | Entity storage, queries, deferred commands and fixed-step scheduling |
| `simulation` | `MBG.Game` | Position/velocity components, movement, gravity and contact resolution |
| `platform` | `MBG.Platform` | Window lifecycle, events and GLFW access |
| `graphics` | `MBG.Graphics` | Resource ownership, pipelines, command recording and presentation contracts |
| `graphics` | `MBG.Graphics.Backend.OpenGL` | OpenGL context setup and native rendering |

Applications live in `apps/`; executable examples live in `examples/`.

## Direct project references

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

The table lists actual `ProjectReference` entries, including references that are
also reachable transitively. Paths are relative to the repository root.

| Project | Direct references |
| --- | --- |
| `MBG.Core` | None |
| `MBG.Engine` | Core |
| `MBG.Game` | Core, Engine |
| `MBG.Platform` | None |
| `MBG.Graphics` | None |
| `MBG.Graphics.Backend.OpenGL` | Graphics, Platform |
| `apps/MBG.App` | Core, Engine, Game |
| `examples/MBG.Demo` | Core, Engine, Game, Graphics, Platform, Graphics.Backend.OpenGL |
| `MBG.Core.Tests` | Core |
| `MBG.Engine.Tests` | Engine |
| `MBG.Graphics.Tests` | Graphics |
| `MBG.Graphics.Backend.OpenGL.Tests` | Graphics.Backend.OpenGL |

Names without the prefix in the right column mean `MBG.<name>`.

The graphics frontend has no dependency on simulation, windowing or native
packages. The OpenGL adapter connects it to Platform. Core has no Engine
dependency. Applications select the concrete backend at composition time.

## External packages

| Consumer | Package | Version | Purpose |
| --- | --- | --- | --- |
| Platform | `Hexa.NET.GLFW` | 1.0.5 | GLFW windowing bindings and native integration |
| OpenGL backend | `OpenTK.Graphics` | 4.9.4 | OpenGL bindings |
| All four test projects | `Microsoft.NET.Test.Sdk` | 17.14.1 | Test discovery/execution |
| All four test projects | `xunit` | 2.9.3 | Test framework |
| All four test projects | `xunit.runner.visualstudio` | 3.1.1 | Test runner integration; private assets |

Core, Engine, Game and Graphics have no external package references. The `.csproj`
files are authoritative for restore inputs and package versions.

## Build and runtime requirements

- All projects target `net11.0`, with nullable reference analysis and implicit
  usings enabled.
- Platform enables preview C# syntax. Platform and the OpenGL backend allow unsafe
  code for native integration.
- Core, Engine and graphics contract/logic tests can run without opening a window.
- Running GLFW/OpenGL requires compatible native GLFW binaries, a desktop session
  and a driver satisfying the requested OpenGL configuration (3.3 or newer).
  NuGet restore supplies managed dependencies; a graphics driver is an environment
  requirement.
- Window and graphics calls use the creating thread; GLFW may additionally require
  the operating system's main thread.

Implementation details belong to [Engine internals](../engine/structure.md) and
[graphics backend contracts](graphics.md). Runtime configuration is documented in
[simulation](../engine/README.md) and [OpenGL](../graphics/opengl.md).
