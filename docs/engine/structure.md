# MBG.Engine source layout

[Engine](README.md) | [Documentation index](../README.md)

The engine is organized by responsibility. Public namespaces follow the source
groups: access views use `MBG.Engine.Ecs.Access`, entity types use
`MBG.Engine.Ecs.Entities`, deferred types use `MBG.Engine.Ecs.Commands.Deferred`,
and query views/enumerables use `MBG.Engine.Ecs.Queries.Chunks` and
`MBG.Engine.Ecs.Queries.Iteration`.

```text
src/MBG.Engine/
  Ecs/
    World.cs                   World construction, registration and entity lifetimes
    World.Components.cs        Component access, addition and removal
    World.Migration.cs         Migration preparation, rollback and commit
    Access/                    ReadOnlyWorld and SystemWorld views
    Entities/                  Handles, locations and entity lifetime storage
    Archetypes/                Canonical component sets and their registry
    Components/                Component IDs, metadata and storage factories
    Storage/                   Chunks and typed component columns
    Execution/                 System-phase and query-lease coordination
    Queries/
      Query.cs                 Filters and matching-archetype cache
      QueryBuilder.cs          Filter construction
      Iteration/               Shared cursor and read/write enumerables
      Chunks/                  Read-only and writable query chunk views
    Commands/
      CommandBuffer.cs         Recording, playback and batch lifetime
      CommandWriter.cs         Recording-only view
      Recording/               Command records and typed command dispatch
      Deferred/                Deferred handles, resolver and creation results
  Runtime/                     Simulation host and execution settings
  Scheduling/                  Scheduler, system contracts and readonly contexts
  Timing/
    Sources/                   Real-time and manual time sources
    Ticks/                     Fixed-step clock and tick values
```

## Dependency boundaries

- `World` owns entity storage, component and archetype registries. Its partial
  files share private state: splitting responsibilities does not require exposing
  storage through additional assembly-wide members.
- `WorldExecution` owns structural-access checks and active query leases.
  Scheduler, host and command playback use the same guard. Query cursors and
  chunk views depend on this guard rather than calling back into `World`.
- `QueryBuilder` receives registries explicitly; `Query` retains the archetype
  registry for cache refresh. Its world reference is only an ownership identity.
- Component metadata creates storage. Typed command execution belongs to
  `ComponentCommandRegistry`, local to each command buffer; component metadata
  does not depend on world mutation or command playback.
- `DeferredEntityResults` owns its dictionary and exposes resolution, insertion
  and invalidation operations. The scheduler cannot manipulate the dictionary.

Mutable storage operations remain internal to protect entity locations and chunk
invariants. See [system contracts](ecs-systems.md) for the current public callback
signatures and [ECS world](ecs.md) for access and query APIs.
