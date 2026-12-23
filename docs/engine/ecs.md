# ECS World and structural operations

[Engine](README.md) | [System integration](ecs-systems.md) | [Entity lifetimes](entities.md)

The snippets use `MBG.Engine.Ecs` for `World`, `MBG.Engine.Ecs.Access` for access
views, `MBG.Engine.Ecs.Entities` for handles, `MBG.Engine.Ecs.Queries` for queries,
`MBG.Engine.Ecs.Commands` for command buffers, and
`MBG.Engine.Ecs.Commands.Deferred` for deferred tickets.

The short storage/command snippets below use the float-based `Position` and
`Velocity` declarations in the MovementSystem example at the end of this page.
For fixed-point components use explicit factories such as `Fixed64.FromInt64(10)`.

`World` owns entity lifetimes, component registration and archetype storage. It is
single-threaded. Handles and component IDs are world-local; a handle does not encode
a world ID, so passing a foreign handle cannot reliably be detected.

## Choosing an access API

| Task | API |
| --- | --- |
| Populate or restructure the world outside system callbacks | `World.Create`, `Add`, `Remove`, `Destroy` |
| Read or update existing values in Tick | `context.World.Read<T>`, `Write<T>`, `Set<T>` |
| Visit matching components | `context.World.Query<T>()` or `Query(description)` |
| Request changes during Tick | `context.Commands`; playback follows all tick callbacks |
| Read state in Frame | `context.World` (`ReadOnlyWorld`) |

`Set` replaces an existing value and is not structural. `CommandWriter.Set` defers
that replacement until playback, whereas `SystemWorld.Set` applies it immediately.

## Presence-only tags

A data component is any unmanaged type with per-entity values. A tag is an
unmanaged type implementing `MBG.Engine.Ecs.ITag`, with no instance fields:

```csharp
public readonly struct RigidbodyTag : ITag { }
public readonly struct Disabled : ITag { }
```

Private fields and auto-property backing fields are also prohibited; static
members are allowed. Invalid tags throw `ArgumentException` before registration.
Classification depends on `ITag`, not struct size or the registration API:
an ordinary one-byte component still has a data column.

Tags share component IDs, archetype signatures and query caches with data
components. `ComponentTypeInfo.IsTag` identifies them, and `Size` is zero for tags
(the managed value size for components). `CreateStorage` throws
`InvalidOperationException` for tags. Chunks contain no tag arrays or tag columns;
presence is represented by the archetype itself.

```csharp
var entity = world.Create(new Velocity { X = 2 }, new RigidbodyTag());
var tagOnly = world.Create(new Disabled());
world.AddTag<Disabled>(entity);
bool disabled = world.Has<Disabled>(entity);
world.RemoveTag<Disabled>(entity); // Remove<Disabled> is also supported

var falling = QueryDescription.Create()
    .WithAll<RigidbodyTag>().WithAll<Velocity>().Without<Disabled>().Build();
foreach (var chunk in world.ReadOnly.Query(falling))
{
    bool rigidbody = chunk.Has<RigidbodyTag>();
    var velocities = chunk.Read<Velocity>();
}
```

Typed creation accepts mixtures of tags and components (up to three distinct
types); tags select the archetype but have no value initialization. Creating from
a prepared archetype containing tags, including tag-only archetypes, also works.
`RegisterComponent<Tag>()` uses the same registry and validation.

`AddTag<T>` and `RemoveTag<T>` require `where T : unmanaged, ITag`.
Adding to a dead entity or adding an already present tag throws
`InvalidOperationException`. Removing from a dead entity or removing an absent
tag returns false and does not register unknown types. Adding/removing a tag is a
structural operation: it may migrate the entity and invalidate component refs and
locations, and is forbidden during query iteration.

Tags have no individual values: `Read<Tag>`, `Write<Tag>` and `Set<Tag>` throw
`InvalidOperationException`, including through world facades and query chunks.
`Add(entity, tagValue)` throws with guidance to use `AddTag<T>()` instead.
There are no dummy refs or spans.

`CommandBuffer` and `CommandWriter` expose `AddTag<T>` and `RemoveTag<T>` for both
`EntityHandle` and `DeferredEntity`, returning void like other structural commands.
Tag addition/removal records no value payload. Use `context.Commands` from tick
systems, including during iteration:

```csharp
var pending = commands.Create(new Velocity(), new RigidbodyTag());
commands.AddTag<Disabled>(pending);
commands.RemoveTag<Disabled>(pending);
commands.Playback();
```

Deferred `Add` and `Set` with tag values fail during recording, preserving pending
commands and completed creation results. Invalid tags and duplicate creation types
are also rejected before recording. Playback order and failure semantics are the
same as for ordinary component operations.

## Deferred structural commands

`MBG.Engine.Ecs.Commands.CommandBuffer` binds to a World at construction. Independent
buffers can target the same or different worlds; playback order between buffers is
chosen by the caller. Recording and playback are single-threaded.

```csharp
CommandBuffer commands = new(world);
DeferredEntity pending = commands.Create(new Position { X = 10 }, new Velocity { X = 2 });
commands.Set(pending, new Position { X = 20 });
commands.Playback();
EntityHandle entity = commands.Resolve(pending);
```

`Destroy`, `Add<T>`, `Set<T>`, `Remove<T>`, `AddTag<T>` and `RemoveTag<T>` accept either EntityHandle or DeferredEntity.
`Set` copies its value when recorded and replaces an existing component only on playback.
Recording does not change World, even when a component type is new. Buffers keep
their own unmanaged type descriptors and copy payload bytes at recording time.
Descriptors are allocated once per type per buffer. Commands are struct records
in a reusable list, payloads occupy a reusable byte array, and creation results
occupy a reusable handle list. There are no boxed components or per-command
objects/delegates. Payload sizes use the managed size of T and are not limited to
64 bits. These bytes are in-process data, not a serialization format.

Playback centrally interprets commands in recording order and calls World.
Recording inside Query is allowed. Playback inside any active Query is rejected
before execution, preserving pending commands and results for a later attempt.
Changes are visible immediately after playback returns.

Failures while executing a command are wrapped in `InvalidOperationException`
with the zero-based command index, operation, target and, when applicable,
buffer-local component type ID. The original exception is available as
`InnerException`.

| Case | Behavior |
| --- | --- |
| Destroy dead/stale/default handle | No-op |
| Remove missing component or dead/stale/default handle | No-op |
| Add existing component | InvalidOperationException during playback |
| Add to dead/stale/default handle | InvalidOperationException during playback |
| Set missing component or dead/stale/default handle | InvalidOperationException during playback |
| Create with repeated component types | ArgumentException during recording; batch and results preserved |
| Default, foreign or expired DeferredEntity as command target | ArgumentException during recording |
| Resolve before Create has executed | InvalidOperationException; TryResolve returns false |
| Create followed by Destroy | Resolve returns the created, now dead handle |

A DeferredEntity is issued only when its Create command is recorded, so commands
cannot precede their ticket's creation. Deferred tickets are not component payload
patches: entity references inside arbitrary component fields are not auto-resolved.

Playback is not a batch transaction. On execution failure, the completed prefix
remains applied, the failing structural operation preserves World's invariants,
and the unexecuted suffix is discarded. Commands and payload length are cleared
in finally. Successfully executed Create results remain resolvable even after a
later command fails; skipped Create results are unresolved.

Creation results remain available until Clear or the next successful recording
operation. Tickets from the completed batch cannot be command targets: resolve
them to EntityHandle first. Resolve does not imply liveness; use World.IsAlive.
Repeated playback without new commands is a no-op and retains results. Clear
discards commands and results and invalidates tickets. Both operations preserve
allocated capacities for reuse. Discarding a completed buffer never destroys its
previously created entities.

## Public operations

```csharp
World world = new(chunkCapacity: 256);
EntityHandle entity = world.Create(new Position { X = 10 }, new Velocity { X = 2 });
ref Position position = ref world.Write<Position>(entity);
position.X += 5;
bool present = world.Has<Position>(entity);
world.Set(entity, new Position { X = 30 });
ref readonly Position current = ref world.Read<Position>(entity);
world.Remove<Position>(entity);
world.Destroy(entity);
```

Components must be unmanaged. `Add<T>` and typed `Create` register types on first use;
explicit `RegisterComponent<T>` is also available. `Has`, `Read`, `Write`, `Set` and
`Remove` do not register types. `CreateEntity`, `DestroyEntity`, `Get` and World-level
`GetRef` aliases have been removed.
`Create(Archetype)` creates zero-initialized components and rejects foreign archetypes.

`World`, `CommandBuffer` and `CommandWriter` support `Create()` and typed `Create`
with one, two or three components. World returns EntityHandle; commands return a
DeferredEntity owned by the current batch. Creation appends directly to the final
archetype, without intermediate empty rows or Add migrations. Values are snapshotted
before storage changes, including arguments passed by reference from existing storage.
Repeated types throw ArgumentException before registration or recording. Structural
access is checked before immediate creation. Failed initialization removes the new
row and entity; prepared metadata and empty chunks may remain cached.

| Operation | Dead/invalid handle | Missing component | Existing component |
| --- | --- | --- | --- |
| IsAlive | false | — | — |
| Has | false | false | true |
| Read / Write | InvalidOperationException | InvalidOperationException | readonly / writable ref |
| Set | InvalidOperationException | InvalidOperationException | replace value, no migration |
| Add | InvalidOperationException | migrate and add | InvalidOperationException |
| Remove | false | false | migrate and return true |
| Destroy | false | — | destroy entity and return true |

Entities without components are alive and occupy rows in the empty archetype.
Removing the last component returns the entity to that archetype. Migration does
not change the handle, generation or entity count.

## Storage and migration

Chunks use fixed-capacity managed SoA arrays. Every occupied row has a handle and
one value in each data-component column. Tags remain in the archetype's type set
but have no columns; column lookup uses a separate type-ID mapping. Only World coordinates structural changes;
chunk insertion, removal and column-copy methods are internal.
Raw `Chunk.GetRef` is internal as well: use `World.Read`/`Write` or query views.
Public archetypes, chunk metadata and entity locations are low-level diagnostics;
application systems should query through their context instead.

Migration prepares the destination archetype and chunk before touching source
data. It appends a destination row, copies common data components by type ID and writes
the added value, if any. Tags require no copying. A copy/write exception removes the appended row. The original
entity and its location remain intact. Newly allocated empty archetypes/chunks or
registered component metadata may remain cached after an unsuccessful operation.

Commit updates the entity location, swap-removes the source row and updates the
location of the source chunk's moved entity. This phase performs no allocation
or user callbacks; its row, type and liveness preconditions have been established
before entry. Destruction additionally releases the ID through EntityManager's
existing generation/free-list logic. Clear destroys all entities through World.

Locations are snapshots, and component refs are valid only until the next
structural change. Do not retain a ref or assume stable row ordering across Add,
Remove, Create, Destroy or Clear. Archetype component sets remain immutable.

## Access and queries

`world.ReadOnly` exposes `EntityCount`, `IsAlive`, `Has<T>`, `ref readonly Read<T>`
and read-only queries. It is a live view, not a snapshot. `world.Access` returns
`SystemWorld`, exposing `EntityCount`, `IsAlive`, `Has<T>`, `ref readonly Read<T>`,
`ref Write<T>`, `Set<T>` and writable queries, but no structural operations. Neither facade
exposes the owning World, EntityManager, Chunk, mutable entity handles or arrays.
There are no implicit conversions exposing the owning World. Create, Destroy,
Add, Remove and Playback are not available through these views.
Missing components and dead handles cause Read/Write to throw InvalidOperationException.

Build an immutable, world-independent description without registering components.
It can be stored in a static readonly field and shared by systems and worlds:

```csharp
QueryDescription moving = QueryDescription.Create()
    .WithAll<Position>()
    .WithAll<Velocity>()
    .Without<Disabled>()
    .Build();
```

`Without<T>()` excludes archetypes containing T. Repeated filters are idempotent;
their order does not matter. WithAll and Without containing the same type causes
Build to throw InvalidOperationException naming that type. A query with no
filters visits all occupied chunks, including the empty-component archetype.
Build snapshots the builder's filters; later builder changes do not affect it.
Descriptions have value equality by required/excluded type sets. They hold no world,
registry, local IDs or compiled cache. The old world-bound Query/QueryBuilder API
has been replaced by QueryDescription.Create().

Each World owns a compiled cache shared by equivalent descriptions and both access
facades. Compilation resolves that world's component IDs: an unregistered required
type means no matches; an unregistered excluded type excludes nothing. Registration
invalidates compiled filters lazily, so later registration/Add is visible on the next
iteration, including through a retained enumerable. Querying never registers types.
Worlds may register the same types in different orders.

Compiled queries cache matching archetypes and inspect newly created archetypes on the next
iteration. Existing archetypes' current chunk lists are traversed each time, so
new chunks and migrations are visible without rebuilding the query. Filters are
evaluated per archetype, never per entity. Empty chunks are skipped.

`access.Query<Position>()`, `access.Query<Position, Velocity>()` and
`access.Query<Position, Velocity, Acceleration>()` are required-component shortcuts.
ReadOnlyWorld provides the same overloads with read-only chunks. They use static
descriptions and the same world-local cache as explicit QueryDescription filters.
Cache entries live for the lifetime of their World; static descriptions do not retain it.

Read-only chunk views expose `ReadOnlySpan<T> Read<T>()`; writable views expose
`Span<T> Write<T>()` and `ReadOnlySpan<T> Read<T>()`. Both expose read-only Entities,
Count and Has<T>. Column spans cover occupied rows only. Missing columns throw.

Use foreach, or dispose manually obtained enumerators with using/finally.
An enumerator acquires its lease in `GetEnumerator`, before the first `MoveNext`,
and holds it until `Dispose`, even after `MoveNext` returns false. It blocks
structural changes, including registration, through World. Do not copy active
enumerators: copies share a lease, so disposing either invalidates both.
Nested enumerators have independent leases. Foreach releases its lease
on completion, break and exceptions. Repeated traversal of a warmed-up query
does not allocate; query preparation, cache growth and increased concurrent
iteration depth may allocate.

Chunk views check that their iteration lease is still active. Already-returned
spans and refs cannot be revoked: use them only during iteration, and never retain
them across structural changes. This is a single-threaded access contract, not
concurrency synchronization. Scheduler-level tick/frame access scoping is separate.

### MovementSystem example

This example has no Scheduler dependency. The caller supplies the tick delta and
the restricted writable facade; velocity columns are consumed read-only.

```csharp
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Access;
using MBG.Engine.Ecs.Queries;

public struct Position { public float X; public float Y; }
public struct Velocity { public float X; public float Y; }

public sealed class MovementSystem
{
    private static readonly QueryDescription Moving = QueryDescription.Create()
        .WithAll<Position>().WithAll<Velocity>().Build();

    public void Update(SystemWorld access, float deltaTime)
    {
        foreach (var chunk in access.Query(Moving))
        {
            var positions = chunk.Write<Position>();
            var velocities = chunk.Read<Velocity>();
            for (int i = 0; i < chunk.Count; i++)
            {
                ref var position = ref positions[i];
                ref readonly var velocity = ref velocities[i];
                position.X += velocity.X * deltaTime;
                position.Y += velocity.Y * deltaTime;
            }
        }
    }
}
```
