# Build, run and verify

[Documentation](README.md) | [Dependencies](architecture/README.md)

## Requirements

Use a .NET SDK capable of targeting `net11.0`. Check the selected SDK with
`dotnet --info`; an older SDK cannot build these projects. Platform uses preview
language features. Package restore requires access to the configured NuGet feeds.

Run the following commands from the repository root:

```sh
dotnet restore MBG.slnx
dotnet build MBG.slnx -c Release --no-restore
dotnet test MBG.slnx -c Release --no-build
```

`--no-build` assumes the same configuration has already been built. For a focused
check, pass the desired test project instead of the solution:

```sh
dotnet test modules/simulation/tests/MBG.Engine.Tests/MBG.Engine.Tests.csproj -c Release
dotnet test modules/graphics/tests/MBG.Graphics.Tests/MBG.Graphics.Tests.csproj -c Release
```

## Run the rendering example

```sh
dotnet run --project examples/MBG.Demo -c Release
```

The [entry point](../examples/MBG.Demo/Program.cs) demonstrates:

1. Selecting an OpenGL 3.3 Core backend and creating a GLFW window.
2. Creating a device and presentation surface.
3. Defining an unmanaged vertex layout and allocating vertex/index buffers.
4. Compiling GLSL, declaring a texture input and creating a sampler.
5. Recording a vertex upload and indexed draw, submitting and presenting with VSync.

Close the window to exit. The entry point does not parse command-line arguments.
`MBG.App` currently has an empty entry point; use the demo for a visible result.

If native startup fails, check the exception for requested versus actual context
properties and consult [OpenGL configuration](graphics/opengl.md). A desktop and
compatible graphics driver are required even when managed compilation succeeds.

## What the tests exercise

To check documentation links and compile/run the selected documentation examples:

```powershell
./scripts/Test-Documentation.ps1 -Manifest ./scripts/documentation-checks.json
```

See the [portable documentation checker](../scripts/README.md) for filters, ANSI
output, manifest configuration and reuse in other projects.

| Project | Scope |
| --- | --- |
| `MBG.Core.Tests` | Numeric conversions, arithmetic, vector/batch operations and geometry |
| `MBG.Engine.Tests` | Entity storage, queries, commands, timing and host/system lifecycle |
| `MBG.Graphics.Tests` | Frontend contracts using a fake backend: recording, validation, retention and failures |
| `MBG.Graphics.Backend.OpenGL.Tests` | Backend option validation, binding mappings and state transitions with injected sinks |

The graphics test projects do not create a real driver context. Use the demo to
exercise native setup and rendering; it is interactive, not an automated smoke test.

## Use the examples in another entry point

Reference the projects containing the APIs you use, then copy a complete example:

- [Controlled fixed-step execution](engine/ecs-systems.md#complete-example)
  requires `MBG.Engine` and uses its Core dependency.
- [Motion and contact setup](game/README.md#controlled-stepping) uses `MBG.Game`.
- [A clear-only window](graphics/README.md#complete-example) uses the OpenGL backend
  with Graphics and Platform.

Use the namespaces shown in each example. ECS and graphics both define a
`CommandBuffer`; qualify the type or use a namespace alias when both APIs occur
in one file.
