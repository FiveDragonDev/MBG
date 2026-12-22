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

`MBG.Demo` runs a continuous producer/consumer ECS simulation with a frame verifier;
press Ctrl+C to stop. `MBG.App` is an empty application entry point, and `MBG.Game`
currently contains no gameplay implementation.

Systems implement `Tick(in TickSystemContext context)` or
`Frame(in FrameSystemContext context)`. Tick uses `context.World` (`SystemWorld`)
for explicit `Read<T>`/`Write<T>` access and `context.Commands` for deferred structural
changes. Frame receives only `ReadOnlyWorld`. See the system integration guide below.
Both interfaces inherit `IGameSystem : IDisposable`, with optional default-empty
Initialize/Dispose callbacks. One host owns one set of system instances and one World;
use `using var host = SimulationHost.CreateBuilder().WithTickRate(50).AddSystem(system).Build()`.
The builder creates a World and a running time source by default; use `WithWorld`,
`WithTimeSource` and `WithPolicy` to supply your own. Initialize explicitly or let the first
Update do it. Disposal releases systems, not the World or injected external services.
See [lifecycle and ownership](docs/engine/systems.md#session-ownership-and-lifecycle).
Tick time exposes `Tick`, fixed `DeltaTime` and `Elapsed`. Frame time exposes real
`FrameDeltaTime`, `InterpolationAlpha` and the current `SimulationTime`.
Systems query chunks with `context.World.Query<Position, Velocity>()` or a reusable
static `QueryDescription` built with `QueryDescription.Create().WithAll<T>().Build()`.
Descriptions need neither a World nor prior component registration; each World owns
the compiled cache, shared by equivalent filters and read-only/writable views.

Run the numeric benchmarks separately:

```sh
dotnet run --project tests/MBG.Core.Benchmarks -c Release -- --filter '*'
```

## Documentation

| Page | Scope |
| --- | --- |
| [Documentation index](docs/README.md) | Entry points to docs |
| [Projects and dependencies](docs/architecture/README.md) | assembly references, external packages, engine call chain |
| [Core](docs/core/README.md) | Type selection, units, representation rules |
| [Geometry](docs/core/geometry/README.md) | Primitive factories, intersections, tolerances, algorithms, edge cases |
| [Timing and scheduling](docs/engine/README.md) | Clock state, update order, scheduler |
| [ECS world](docs/engine/ecs.md) | Components, queries, storage, deferred commands |
| [System integration](docs/engine/ecs-systems.md) | Tick/frame contracts, playback, runnable example |

Projects target platform: `net11.0`. Solution: `MBG.slnx`.
