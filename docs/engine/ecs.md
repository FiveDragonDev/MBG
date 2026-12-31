# World, components and tags

[Simulation](README.md) | [Queries](queries.md) | [Deferred commands](commands.md)

`MBG.Engine.Ecs.World` owns entities, component registration and archetype storage.
A component is an unmanaged value attached to an entity. Entities with the same
set of component types share an archetype; queries visit their occupied chunks.
All operations are single-threaded.

## Complete example

```csharp
using MBG.Engine.Ecs;

World world = new(chunkCapacity: 256);
var entity = world.Create(new Position { X = 10 }, new Velocity { X = 2 });

world.Write<Position>(entity).X += 5;
world.Set(entity, new Velocity { X = 3 });

foreach (var chunk in world.Access.Query<Position, Velocity>())
{
    var positions = chunk.Write<Position>();
    var velocities = chunk.Read<Velocity>();
    for (int i = 0; i < chunk.Count; i++)
        positions[i].X += velocities[i].X;
}

Console.WriteLine(world.Read<Position>(entity).X); // 18
world.Remove<Velocity>(entity);
world.Destroy(entity);
Console.WriteLine(world.IsAlive(entity)); // False

public struct Position { public float X; }
public struct Velocity { public float X; }
```

These are example components, independent of the supplied fixed-point motion
components. For a scheduled fixed-step version, see the
[complete system example](ecs-systems.md#complete-example).

## Creation and registration

| API | Use |
| --- | --- |
| `Create()` | Create an alive entity with no components |
| `Create(value)` / `Create(a, b)` / `Create(a, b, c)` | Create with one to three distinct unmanaged types |
| `Create(archetype)` | Create zero-initialized data in an archetype belonging to this World |
| `RegisterComponent<T>()` | Prepare type metadata explicitly |
| `Add(entity, value)` | Attach a previously absent data component |
| `AddTag<T>(entity)` | Attach a presence-only tag |

Typed creation and `Add` register new types automatically. `Has`, `Read`, `Write`,
`Set` and `Remove` do not. Creation rejects repeated types before registration.
Typed values are copied before storage changes, including when inputs refer to
existing component storage. Creation writes directly into the final archetype.

An empty entity still occupies a row and contributes to `EntityCount`. Removing
its last component leaves it alive. `Clear()` destroys all entities; use a new
World when a fresh registry/cache lifetime is needed.

## Reading and changing values

| Operation | Alive entity with component | Missing component or dead handle |
| --- | --- | --- |
| `IsAlive(entity)` | `true` for a live handle | `false` for a dead/invalid handle |
| `Has<T>(entity)` | `true` | `false` |
| `Read<T>(entity)` | `ref readonly T` | `InvalidOperationException` |
| `Write<T>(entity)` | `ref T` | `InvalidOperationException` |
| `Set(entity, value)` | Replace existing value | `InvalidOperationException` |
| `Add(entity, value)` | Throws if already present | Adds if alive; throws if dead |
| `Remove<T>(entity)` | Removes and returns `true` | `false` |
| `Destroy(entity)` | Destroys and returns `true` | `false` |

`Set` and writes through refs are value changes. `Create`, `Destroy`, `Add`,
`Remove`, tag changes and `Clear` are structural changes: they can move rows and
invalidate refs and locations. Keep an `EntityHandle` to identify an entity over
time, and reacquire its component refs when needed.

Handles and type IDs are World-local. A handle contains no World identity, so a
foreign handle can accidentally match a local one. `IsValid` checks encoding;
`world.IsAlive` checks current lifetime. See [entity lifetimes](entities.md).

## Presence-only tags

A tag is an unmanaged type implementing `ITag` with no instance fields. It records
membership without allocating a per-entity data column. Static members are allowed;
private fields and auto-property backing fields are not.

The following recipe assumes `world` and `entity` from the example above, before
the entity is destroyed:

```csharp
world.AddTag<Disabled>(entity);
bool disabled = world.Has<Disabled>(entity);
world.RemoveTag<Disabled>(entity);

public readonly struct Disabled : ITag { }
```

Typed creation also accepts tags, for example `world.Create(new Disabled())`.
Ordinary empty structs without `ITag` remain data components. Tag metadata has
`IsTag = true` and `Size = 0`; `CreateStorage` is invalid for tags.

- Use `Has<T>`, `WithAll<T>` and `Without<T>` to inspect/filter tag presence.
- `Read<Tag>`, `Write<Tag>` and `Set<Tag>` throw; tags have no value or span.
- `Add(entity, tagValue)` throws; use `AddTag<T>` instead.
- Adding an existing tag or adding to a dead entity throws.
- Removing an absent tag or removing from a dead entity returns false.
- Tag changes are structural and follow the same iteration/phase restrictions
  as data-component additions and removals.

## Access views and execution phases

| Access | Available operations | Typical caller |
| --- | --- | --- |
| `World` | Storage setup, structural operations and value access | Application setup, standalone processing |
| `world.Access` / `SystemWorld` | Read/write existing values, queries, liveness | Initialization and tick callbacks |
| `world.ReadOnly` / `ReadOnlyWorld` | Read values, read-only queries, liveness | Frame callbacks and inspection |

Both views expose `EntityCount`, `IsAlive` and `Has<T>`. Neither exposes the owning
World or mutable storage arrays. A read-only view is live, not a copy of values.

During initialization, ticks and frames, structural changes through the World
are rejected, including through a separately captured reference. During ticks,
record them through `context.Commands`. Active query enumerators impose a separate
structural guard even outside callbacks. See [query lifetimes](queries.md#access-lifetimes)
and [command playback](commands.md).

## Storage model

Archetypes have immutable type sets. Chunks contain a handle array and one typed
array per data component (structure-of-arrays); tags occupy only the type set.
Adding/removing types migrates rows and preserves entity identity. Removal swaps
the last row into the vacated position, so iteration order is not stable.

Prefer chunk queries for bulk processing, small unmanaged components for state,
and tags for presence-only filters. Avoid retaining row indices or component refs
as entity identity. [Engine internals](structure.md) details migration rollback,
cache invalidation and storage boundaries.

Source: [World implementation](../../modules/simulation/src/MBG.Engine/Ecs).
