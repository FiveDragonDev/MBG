# MBG.Engine source layout

[Engine](README.md) | [Documentation index](../README.md)

The engine lives in `modules/simulation/src/MBG.Engine`, alongside `MBG.Game`.
Its tests live in `modules/simulation/tests/MBG.Engine.Tests`. See the
[repository layout](../architecture/README.md#repository-layout) for module boundaries.

The engine is organized by responsibility. Public namespaces follow the source
groups: access views use `MBG.Engine.Ecs.Access`, entity types use
`MBG.Engine.Ecs.Entities`, deferred types use `MBG.Engine.Ecs.Commands.Deferred`,
and query views/enumerables use `MBG.Engine.Ecs.Queries.Chunks` and
`MBG.Engine.Ecs.Queries.Iteration`.

```text
modules/simulation/src/MBG.Engine/
  Ecs/
    World.cs                   World construction, registration and entity lifetimes
    World.Creation.cs          Typed creation directly into the final archetype
    World.Components.cs        Component access, addition and removal
    World.Migration.cs         Migration preparation, rollback and commit
    Access/                    ReadOnlyWorld and SystemWorld views
    Entities/                  Handles, locations and entity lifetime storage
    Archetypes/                Canonical component sets and their registry
    Components/                Component IDs, metadata and storage factories
    Storage/                   Chunks and typed component columns
    Execution/                 System-phase and query-lease coordination
    Queries/
      QueryDescription.cs      Immutable type filters, builder and generic shortcuts
      CompiledQuery.cs         Internal world-local IDs and matching-archetype cache
      Iteration/               Shared cursor and read/write enumerables
      Chunks/                  Read-only and writable query chunk views
    Commands/
      CommandBuffer.cs         Recording, playback and batch lifetime
      CommandWriter.cs         Recording-only view
      Recording/               Command records and typed command dispatch
      Deferred/                Deferred handles, resolver and creation results
  Runtime/                     Simulation host, session builder and execution settings
  Scheduling/                  Scheduler, system contracts and readonly contexts
  Timing/
    Sources/                   Real-time and manual time sources
    Ticks/                     Fixed-step clock, TickTime and FrameTime values
```

## Dependency boundaries

- `World` owns entity storage, component and archetype registries. Its partial
  files share private state: splitting responsibilities does not require exposing
  storage through additional assembly-wide members.
- `WorldExecution` owns structural-access checks and active query leases.
  Scheduler, host and command playback use the same guard. Query cursors and
  chunk views depend on this guard rather than calling back into `World`.
- `QueryDescription` holds only component types and has set-based value equality.
  `World` interns equivalent descriptions into its own `CompiledQuery` cache.
  Compiled queries retain registries, recompile after component registration and
  scan new archetypes lazily. Static descriptions never retain a World.
- Component metadata creates storage. Typed command execution belongs to
  `ComponentCommandRegistry`, local to each command buffer; component metadata
  does not depend on world mutation or command playback.
- `DeferredEntityResults` owns its dictionary and exposes resolution, insertion
  and invalidation operations. The scheduler cannot manipulate the dictionary.

Mutable storage operations remain internal to protect entity locations and chunk
invariants. See [system contracts](ecs-systems.md) for the current public callback
signatures and [ECS world](ecs.md) for access and query APIs.
