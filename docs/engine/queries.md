# Queries and access lifetimes

[World](ecs.md) | [Systems](systems.md) | [Deferred commands](commands.md)

Queries filter archetypes by component/tag presence and yield chunks of matching
entities. Filtering happens once per archetype rather than once per entity.
Empty chunks are skipped.

## Complete example

```csharp
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Queries;

World world = new();
world.Create(new Position { X = 10 }, new Velocity { X = 2 });
world.Create(new Position { X = 20 }, new Velocity { X = 3 }, new Disabled());

QueryDescription moving = QueryDescription.Create()
    .WithAll<Position>()
    .WithAll<Velocity>()
    .Without<Disabled>()
    .Build();

foreach (var chunk in world.Access.Query(moving))
{
    var positions = chunk.Write<Position>();
    var velocities = chunk.Read<Velocity>();
    for (int i = 0; i < chunk.Count; i++)
        positions[i].X += velocities[i].X;
}

foreach (var chunk in world.ReadOnly.Query<Position>())
    foreach (var position in chunk.Read<Position>())
        Console.WriteLine(position.X); // Values are 12 and 20; order is unspecified.

public struct Position { public float X; }
public struct Velocity { public float X; }
public readonly struct Disabled : ITag { }
```

## Filter descriptions

`QueryDescription` is immutable and World-independent. Keep recurring descriptions
in static readonly fields. `Build()` snapshots the builder; later edits do not
change earlier descriptions. Required and excluded type sets define value equality.

| Filter | Meaning |
| --- | --- |
| `WithAll<T>()` | Require type presence |
| `Without<T>()` | Exclude type presence |
| No filters | Visit all occupied chunks, including empty-component entities |
| Repeated identical filters | Idempotent |
| Same type required and excluded | `Build()` throws `InvalidOperationException` |

`Query<T>()`, `Query<T1,T2>()` and `Query<T1,T2,T3>()` are required-type shortcuts.
`SystemWorld` and `ReadOnlyWorld` use the same World-local compiled cache.
Querying never registers a component type: an unknown required type produces no
matches; an unknown excluded type excludes nothing. Later registration is visible
on the next traversal, even through a retained enumerable.

## Chunk API

| Member | Contract |
| --- | --- |
| `Count` | Number of occupied rows |
| `Entities` | Read-only entity handles corresponding to the component span indices |
| `Has<T>()` | Whether this archetype contains the type; works for tags |
| `Read<T>()` | `ReadOnlySpan<T>` over occupied component rows |
| `Write<T>()` | `Span<T>`; available only on writable chunks |

Reading a missing column or a tag value throws. Reading and writing different
columns at the same row index addresses the same entity. Components not named in
the filter can be accessed if present, but test `Has<T>` when presence is optional.

## Access lifetimes

| Value | Valid use |
| --- | --- |
| Description | Retain and share across Worlds |
| Query enumerable | Retain for repeated traversal of the same World |
| Enumerator | Dispose after traversal; do not copy active enumerators |
| Chunk view | Only while its iteration lease is active |
| Returned span/ref | Only during the active iteration; never across structural changes |
| World component ref / location | Until the next structural change |
| System access view | Within its callback |

`GetEnumerator()` acquires a structural lease before the first `MoveNext()`.
Reaching the end does not release it: `Dispose()` does. `foreach` releases it on
completion, `break` and exceptions; use `using`/`finally` for manual enumerators.
Copies of an enumerator share a lease, so disposing either invalidates both.
Nested queries have independent leases.

An active lease blocks structural operations and playback. Value writes and
command recording remain allowed. Chunk methods check lease validity, but an
already-returned span/ref cannot be revoked. This is a single-threaded lifetime
contract, not synchronization.

## Efficient repeated processing

- Reuse descriptions; do not rebuild identical filters inside every tick.
- Call `context.PrepareQuery(description)` in system initialization to warm the
  World-local cache without iterating.
- Use read-only spans for inputs and writable spans only for outputs.
- Record structural changes and let playback happen after iteration.
- Use [batch arithmetic](../core/mathematics/batch.md) for compatible contiguous data.

Warmed repeated traversal does not allocate. Initial compilation, cache growth
and increased concurrent iteration depth can allocate. Compiled queries resolve
local type IDs after registration changes and scan newly created archetypes
lazily. They traverse current chunk lists, so new chunks and migrations are visible
without recreating the description.

Source: [query implementation](../../modules/simulation/src/MBG.Engine/Ecs/Queries).
