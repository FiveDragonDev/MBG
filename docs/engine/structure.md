# MBG.Engine source layout

The engine is organized by responsibility. Public namespaces are kept stable;
subdirectories such as `Access`, `Iteration` and `Deferred` group implementation
files without adding namespace segments to existing public types.

```text
src/MBG.Engine/
  Ecs/
    World.cs                   World construction, registration and entity lifetimes
    World.Components.cs        Component access, addition and removal
    World.Migration.cs         Migration preparation, rollback and commit
    Access/                    ReadOnlyWorld and WorldAccess views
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
  Scheduling/                  Scheduler and system contracts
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
invariants. Public API signatures and namespaces, including
`MBG.Engine.Entities`, remain compatible with existing consumers.
