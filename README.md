# MBG

C# libraries for fixed-point mathematics, 2D geometry, and a single-threaded
archetype ECS with fixed-step simulation and frame systems.

## Build and run

All projects target `net11.0`. Install a .NET SDK that supports this target
(including preview support when using a preview SDK). Run from the repository root:

```sh
dotnet restore MBG.slnx
dotnet build MBG.slnx -c Release --no-restore
dotnet test MBG.slnx -c Release --no-build
dotnet run --project examples/MBG.Demo -c Release
```

`MBG.Demo` opens an OpenGL 3.3 window and renders a triangle. Close the window to stop.
Run with `-- --smoke-test` to render three frames in a hidden window and exit,
or `-- --physics` to drop a circle onto a box floor and print position and velocity
(Ctrl+C to stop). `MBG.App` is an empty application entry point.
`MBG.Game` provides fixed-step movement, configurable gravity, and box/circle collisions; see the
[game module guide](docs/game/README.md) for setup and component semantics.

Run the numeric benchmarks separately:

```sh
dotnet run --project tests/MBG.Core.Benchmarks -c Release -- --filter '*'
```

## How the engine fits together

- **World** stores entities and unmanaged components. Use `Create` to populate it
  before running systems.
- **Tick systems** implement `ITickSystem`. They read and write component values
  through `context.World` and record deferred changes through `context.Commands`.
  All tick callbacks run before their commands are played back.
- **Frame systems** implement `IFrameSystem`. They receive a live read-only World
  view and timing data for presentation. Each host update runs zero or more fixed
  ticks, followed by one frame phase if tick execution and playback succeed.
- **SimulationHost** owns system initialization and disposal. Its builder supplies
  a World, a running clock source, 50 ticks per second and a five-tick update budget
  by default. Call `Update()` from your application loop; dispose the host with `using`.

Start with the [complete runnable example](docs/engine/ecs-systems.md#complete-example).
Then read [system ownership](docs/engine/systems.md#session-ownership-and-lifecycle),
[queries and access](docs/engine/ecs.md#access-and-queries), and
[tick budgets and dropped time](docs/engine/README.md#workload-limits).

## Documentation

### Graphics and platform

`MBG.Graphics` exposes buffers, shader programs, validated vertex layouts and indexed
triangle drawing. `MBG.Platform` owns GLFW windows; by default windows have no client API.
`MBG.Graphics.Backend.OpenGL` owns all OpenGL context operations and OpenTK bindings.
At application setup, construct `GLFWWindowSystem(GLGraphicsDevice.ConfigureWindow)`
and then `GLGraphicsDevice.CreateGLDevice(window)`.
The demo shows the complete setup and frame loop, including framebuffer-sized viewports.

Use window and graphics operations on the window system's creating thread (the main
thread on platforms that require it). Dispose graphics resources/device before the
window, and the window before the window system. Device disposal also releases any
remaining owned resources. Resources cannot be shared across devices.
Rendering follows `CreateCommandEncoder()` → `BeginRenderPass(target)` → bindings/draws
→ `EndRenderPass()` → `device.Submit(encoder.Finish())` → `target.Present(mode)`.
Set `device.PresentationTarget.Resize(width, height)` from framebuffer dimensions first.
Pipelines support fluent vertex/fragment shader, vertex layout, blend and depth state setup.
Shader inputs use `ShaderCode`, with explicit format, bytes and entry point. Query
`SupportsShaderFormat` before selecting assets; no shader cross-compilation is implied.
External assemblies can implement `IGraphicsDeviceBackend`, `IBufferBackend`,
`IShaderProgramBackend`, `IGraphicsPipelineBackend` and `IRenderCommandBackend`, then pass the backend to
`new GraphicsDevice(backend)`. No friend assembly registration is required.
See [backend contracts](docs/architecture/graphics.md) for ownership and execution rules.
`DrawIndexed` accepts `ushort`/`uint` indices and per-vertex layouts; double-precision
vertex inputs and instanced drawing are not currently supported by the 3.3 backend.

The native rendering regression test is opt-in and needs a desktop session with an
OpenGL 3.3 driver. Run it in PowerShell with:

```powershell
$env:MBG_TEST_OPENGL = '1'
dotnet test tests/MBG.Graphics.Tests -c Release
```

| Page | Scope |
| --- | --- |
| [Documentation index](docs/README.md) | Entry points to docs |
| [Projects and dependencies](docs/architecture/README.md) | assembly references, external packages, engine call chain |
| [Core](docs/core/README.md) | Type selection, units, representation rules |
| [Geometry](docs/core/geometry/README.md) | Primitive factories, intersections, tolerances, algorithms, edge cases |
| [Timing and scheduling](docs/engine/README.md) | Clock state, update order, scheduler |
| [ECS world](docs/engine/ecs.md) | Components, queries, storage, deferred commands |
| [System integration](docs/engine/ecs-systems.md) | Tick/frame contracts, playback, runnable example |
| [API migration](docs/engine/migration.md) | Old names, current replacements and lifetime rules |

