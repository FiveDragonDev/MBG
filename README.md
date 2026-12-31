# MBG

Current code covers fixed-point mathematics, 2D geometry, an archetype ECS,
fixed-step scheduling, motion and collision systems, GLFW windows, and indexed
rendering through an OpenGL 3.3 backend.

## Build and run

All projects target `net11.0`. Install a .NET SDK that supports this target;
`MBG.Platform` also enables preview C# syntax. Run from the repository root:

```sh
dotnet restore MBG.slnx
dotnet build MBG.slnx -c Release --no-restore
dotnet test MBG.slnx -c Release --no-build
dotnet run --project examples/MBG.Demo -c Release
```

The solution includes the Core and Engine test projects. The demo requires a
desktop session and an OpenGL 3.3 driver. It opens an 800 × 600 window, draws a
textured quad using two indexed triangles, and exits when the window closes.
Its entry point currently ignores command-line arguments. `MBG.App` has an empty
entry point.

The benchmark project is outside the solution and builds separately:

```sh
dotnet run --project tests/MBG.Core.Benchmarks -c Release -- --filter '*'
```

## Source map

| Project | Implemented responsibilities |
| --- | --- |
| `MBG.Core` | Q16.16/Q32.32 values, angles, normalized fractions, vectors, span-based batch operations, geometric queries |
| `MBG.Engine` | Entity lifetimes, archetypes, chunk storage, queries, deferred commands, clock, system lifecycle and scheduling |
| `MBG.Game` | Position/velocity components, gravity, movement, discrete box/circle collision resolution |
| `MBG.Platform` | GLFW initialization, window lifetime, event pumping and window event queues |
| `MBG.Graphics` | Device/resource ownership, vertex layouts, pipelines, command recording and presentation sequencing |
| `MBG.Graphics.Backend.OpenGL` | OpenGL context configuration, buffers, textures, GLSL programs and indexed triangle execution |
| `MBG.Demo` | Window/device setup, shader, buffer and texture creation, rendering loop |

See [project references and packages](docs/architecture/README.md).

## Simulation usage

1. Create a `World` and populate it with unmanaged components.
2. Register `ITickSystem` and `IFrameSystem` instances using
   `SimulationHost.CreateBuilder().WithWorld(world).AddSystem(system).Build()`.
3. Call `host.Update()` from the application loop. The defaults are 50 ticks per
   second, a running stopwatch source, and at most five ticks per update.
4. Dispose the host to dispose its systems. Initialization happens on the first
   update, or explicitly through `host.Initialize()`.

Tick systems write existing values through `context.World` and record deferred
changes through `context.Commands`. All tick callbacks run before command playback.
Frame systems receive a live read-only World view and timing values after the
completed ticks. The World and scheduler are single-threaded.

Start with the [complete ECS example](docs/engine/ecs-systems.md#complete-example)
or the [motion and collision setup](docs/game/README.md#setup).

## Rendering usage

Construct `var graphics = new OpenGLBackend(options)`, then use
`graphics.CreateWindowSystem()`, `windows.CreateWindow(windowInfo)` and
`graphics.CreateDevice(window)`. For each frame:

```text
ProcessEvents → PollEvents → read framebuffer dimensions
Resize target → CreateCommandEncoder → BeginRenderPass
Clear → SetPipeline → SetTexture → SetVertexBuffer → SetIndexBuffer → DrawIndexed
EndRenderPass → Finish → Submit → Present
```

Skip rendering when either framebuffer dimension is zero. Use window and graphics
operations on the creating thread; use the main thread where required by GLFW.
Dispose graphics resources/device before the window, and the window before the
window system. Resources belong to one device.

See [rendering and backend contracts](docs/architecture/graphics.md),
[window and event handling](docs/platform/README.md), and the
[complete rendering entry point](examples/MBG.Demo/Program.cs).

## Technical reference

| Page | Scope |
| --- | --- |
| [Documentation index](docs/README.md) | All reference pages |
| [Numeric types](docs/core/README.md) | Representation, conversions, units and type selection |
| [Geometry](docs/core/geometry/README.md) | Shapes, intersections, tolerances and algorithms |
| [Timing](docs/engine/README.md) | Time sources, tick queue, update budget and precision |
| [ECS world](docs/engine/ecs.md) | Components, tags, storage, queries and structural commands |
| [Systems](docs/engine/systems.md) | Initialization, ownership, failure behavior and interpolation |
| [Motion and collisions](docs/game/README.md) | Component semantics, registration order and solver limits |
| [ECS system API](docs/engine/ecs-systems.md) | Callback contexts, access lifetimes, deferred creation and complete examples |
