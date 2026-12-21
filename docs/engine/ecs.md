# ECS World and structural operations

`MBG.Engine.Ecs.World` owns its entity manager, component registry and archetype
registry. It is single-threaded. Handles and component IDs are world-local;
the packed entity handle does not encode a world ID.

## Public operations

```csharp
World world = new(chunkCapacity: 256);
EntityHandle entity = world.CreateEntity();
world.Add(entity, new Position { X = 10 });
ref Position position = ref world.Get<Position>(entity);
position.X += 5;
bool present = world.Has<Position>(entity);
world.Remove<Position>(entity);
world.DestroyEntity(entity);
```

Components must be unmanaged. `Add<T>` registers T on first use; explicit
`RegisterComponent<T>` is also available. `Has`, `Get` and `Remove` do not register
types. `Create`, `Destroy` and `GetRef` remain available as equivalent APIs.
`Create(Archetype)` creates zero-initialized components and rejects foreign archetypes.

| Operation | Dead/invalid handle | Missing component | Existing component |
| --- | --- | --- | --- |
| IsAlive | false | — | — |
| Has | false | false | true |
| Get / GetRef | InvalidOperationException | InvalidOperationException | writable ref |
| Add | InvalidOperationException | migrate and add | InvalidOperationException |
| Remove | false | false | migrate and return true |
| Destroy / DestroyEntity | false | — | destroy entity and return true |

Entities without components are alive and occupy rows in the empty archetype.
Removing the last component returns the entity to that archetype. Migration does
not change the handle, generation or entity count.

## Storage and migration

Chunks use fixed-capacity managed SoA arrays. Every occupied row has a handle and
one value in each component column. Only World coordinates structural changes;
chunk insertion, removal and column-copy methods are internal.

Migration prepares the destination archetype and chunk before touching source
data. It appends a destination row, copies common components by type ID and writes
the added value. A copy/write exception removes the appended row. The original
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

`world.ReadOnly` exposes `EntityCount`, `IsAlive`, `Has<T>`, `ref readonly Get<T>`
and read-only queries. It is a live view, not a snapshot. `world.Access` exposes
`ref Get<T>` and writable queries, but no structural operations. Neither facade
exposes the owning World, EntityManager, Chunk, mutable entity handles or arrays.
Missing components and dead handles cause Get to throw InvalidOperationException.

Register filter types before building a query. Prepare it once and retain it:

```csharp
world.RegisterComponent<Position>();
world.RegisterComponent<Velocity>();
Query moving = world.CreateQueryBuilder()
    .WithAll<Position>()
    .WithAll<Velocity>()
    .Build();
```

`Without<T>()` excludes archetypes containing T. Repeated filters are idempotent;
All and None containing the same type produces an empty result. A query with no
filters visits all occupied chunks, including the empty-component archetype.
Queries belong to one World and reject use through another World's facades.
Build snapshots the builder's filters; later builder changes do not affect it.

Queries cache matching archetypes and inspect newly created archetypes on the next
iteration. Existing archetypes' current chunk lists are traversed each time, so
new chunks and migrations are visible without rebuilding the query. Filters are
evaluated per archetype, never per entity. Empty chunks are skipped.

Read-only chunk views expose `ReadOnlySpan<T> Get<T>()`; writable views expose
`Span<T> Get<T>()` and `ReadOnlySpan<T> Read<T>()`. Both expose read-only Entities,
Count and Has<T>. Column spans cover occupied rows only. Missing columns throw.

Use foreach, or dispose manually obtained enumerators with using/finally.
An active enumerator blocks structural changes, including registration, through
World. Nested enumerators have independent leases. Foreach releases its lease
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
using MBG.Engine.Ecs.Queries;

public struct Position { public float X; public float Y; }
public struct Velocity { public float X; public float Y; }

public sealed class MovementSystem
{
    private readonly Query _moving;

    public MovementSystem(World world)
    {
        world.RegisterComponent<Position>();
        world.RegisterComponent<Velocity>();
        _moving = world.CreateQueryBuilder()
            .WithAll<Position>().WithAll<Velocity>().Build();
    }

    public void Tick(WorldAccess access, float deltaTime)
    {
        foreach (var chunk in access.Query(_moving))
        {
            var positions = chunk.Get<Position>();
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
