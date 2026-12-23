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

`MBG.Demo` drops a circle onto a box floor and prints position and velocity;
press Ctrl+C to stop. `MBG.App` is an empty application entry point.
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

