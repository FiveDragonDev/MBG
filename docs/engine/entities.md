# Entity lifetimes

[Engine](README.md) | [ECS world](ecs.md)

`MBG.Engine.Ecs.Entities.EntityManager` owns entity lifetimes for a single ECS world.
It uses the 64-bit `EntityHandle`: a 24-bit slot ID and a 40-bit generation.

```csharp
using MBG.Engine.Ecs.Entities;

EntityManager entities = new(initialCapacity: 256);
EntityHandle entity = entities.Create();

bool alive = entities.IsAlive(entity); // true
bool destroyed = entities.Destroy(entity); // true
bool stale = entities.IsAlive(entity); // false
```

`Destroy` returns false for invalid or stale handles. Free IDs are reused with an
incremented generation. `Clear` destroys all live entities without resetting
generations or releasing capacity. IDs whose generation reaches its maximum are
retired on destruction, so old handles never become live again through wraparound.

`Count` is the live entity count; `Capacity` is allocated slot capacity.
`EnsureCapacity` reserves slots ahead of time. There are at most 2^24 slots.
Creation is amortized O(1), destruction and liveness checks are O(1), and iteration
and clearing are O(live count). Storage is O(capacity).

Use `foreach` to visit live entities without allocating an enumerator when the
manager is statically typed as `EntityManager`. Order is unspecified: removal moves
the last live entity into the removed entity's position. Structural changes
invalidate enumerators. To destroy entities while processing a selection, copy
handles first:

```csharp
var snapshot = new EntityHandle[entities.Count];
entities.CopyTo(snapshot);
foreach (var handle in snapshot)
    entities.Destroy(handle);
```

The manager is not thread-safe.

Handles are manager-local: two managers may issue
identical handles, so `IsAlive` cannot detect a handle passed from another world.
`EntityHandle.IsValid` only checks the handle's encoding; use `IsAlive` for liveness.

`World` coordinates component cleanup, chunk row removal and entity locations with
entity destruction. For entities with components, use `World.Create` and
`World.Destroy`; the standalone manager stores identity and lifetime data only.

Source: [entity storage](../../modules/simulation/src/MBG.Engine/Ecs/Entities).
