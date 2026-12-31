# MBG

Technical documentation for the numeric, simulation, windowing and rendering code
in this repository.

## Build and run

Install a .NET SDK supporting `net11.0`. From the repository root:

```sh
dotnet restore MBG.slnx
dotnet build MBG.slnx -c Release --no-restore
dotnet test MBG.slnx -c Release --no-build
dotnet run --project examples/MBG.Demo -c Release
```

The demo opens an 800 × 600 GLFW window and renders a textured indexed quad with
an animated vertex upload. It requires a desktop session and an OpenGL 3.3 driver.
See [build requirements and checks](docs/getting-started.md) for details.
See [test strategy and scenario coverage](docs/testing.md) for focused test runs.

## Documentation

Start at the **[technical documentation index](docs/README.md)**, or choose a task:

| Task | Guide |
| --- | --- |
| Understand project references and native requirements | [Dependencies](docs/architecture/README.md) |
| Choose numeric types and coordinate units | [Mathematics and geometry](docs/core/README.md) |
| Create entities and process components | [ECS world](docs/engine/ecs.md) |
| Run fixed ticks and frame callbacks | [Simulation](docs/engine/README.md) |
| Configure movement, gravity and contacts | [Motion and collisions](docs/game/README.md) |
| Create a window and consume events | [Windowing](docs/platform/README.md) |
| Create a device and render a frame | [Rendering](docs/graphics/README.md) |

## Source layout

Production projects live in `modules/<area>/src`; tests live in
`modules/<area>/tests`. Public namespaces follow project names.

| Location | Projects / contents |
| --- | --- |
| `modules/foundation` | `MBG.Core`: fixed-point values, vectors, batch operations and geometry |
| `modules/simulation` | `MBG.Engine`: ECS and fixed-step execution; `MBG.Game`: motion and collision components/systems |
| `modules/platform` | `MBG.Platform`: window contracts and GLFW implementation |
| `modules/graphics` | `MBG.Graphics`: rendering API; `MBG.Graphics.Backend.OpenGL`: native implementation |
| `examples/MBG.Demo` | Complete rendering entry point |
| `apps/MBG.App` | Application entry point, currently empty |
| `docs` | API guides and implementation reference |
| `scripts` | Repository maintenance scripts |

For source changes, follow the [C# style guide](docs/csharp-style.md).
