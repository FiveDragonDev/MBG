# Deferred structural commands

[World](ecs.md) | [Queries](queries.md) | [System examples](ecs-systems.md)

Commands record changes now and apply them later. Use `context.Commands` during
ticks, or a World-bound `MBG.Engine.Ecs.Commands.CommandBuffer` for standalone
processing. Recording does not mutate World or register component types.

## Complete standalone example

```csharp
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Commands;

World world = new();
CommandBuffer commands = new(world);
var pending = commands.Create(new Position { X = 10 });
commands.Set(pending, new Position { X = 20 });
commands.AddTag<Selected>(pending);
commands.Playback();

var entity = commands.Resolve(pending);
Console.WriteLine(world.Read<Position>(entity).X); // 20
Console.WriteLine(world.Has<Selected>(entity)); // True

public struct Position { public float X; }
public readonly struct Selected : ITag { }
```

`CommandBuffer` is reusable and is not an `IDisposable` resource. `Clear()` drops
pending work and creation results while keeping allocated capacities.

## Recording API

| Operation | Effect at playback |
| --- | --- |
| `Create()` / `Create(a)` / `Create(a,b)` / `Create(a,b,c)` | Create an entity and associate its handle with a returned ticket |
| `Destroy(target)` | Destroy if alive; otherwise no-op |
| `Add(target, value)` | Add an absent component; dead target or existing component throws |
| `Set(target, value)` | Replace an existing value; dead target or missing component throws |
| `Remove<T>(target)` | Remove if present; absent/dead target is a no-op |
| `AddTag<T>(target)` / `RemoveTag<T>(target)` | Change tag presence with the corresponding add/remove semantics |

Targets can be `EntityHandle` or `DeferredEntity`. Creation accepts at most three
distinct types, including tags. Values are copied when recorded, so subsequent
changes to the input do not change the command. Deferred `Set` applies only at
playback; `context.World.Set` applies immediately.

Duplicate creation types, invalid tags, tag-valued `Add`/`Set` and invalid deferred
targets are rejected during recording without discarding existing work/results.

## Tickets and creation results

A `DeferredEntity` is a ticket, not a live handle. As a command target it belongs
only to the buffer and recording batch that issued it. Default, foreign and
expired tickets are rejected. Commands cannot precede their ticket's creation.

After playback, `Resolve(ticket)` returns the created handle; `TryResolve`
returns false when no result exists. Resolution does not imply liveness: creating
then destroying an entity leaves a resolvable but dead handle. Check `IsAlive`.
Entity references inside arbitrary component fields are not automatically patched.

Standalone results survive until `Clear` or the next successful recording
operation. Repeated playback with no new work retains results. A completed ticket
cannot target a new batch: resolve it and use its `EntityHandle` instead.

## Scheduler integration

Each tick registration has its own buffer. `CommandWriter` exposes recording only;
systems cannot play back, clear or resolve through it. All tick callbacks run
before any buffer is played back; buffers play in registration order.

Store a creation ticket and resolve it through `context.CreatedEntities` in the
**next tick**. The resolver exposes the previous playback's successful creations
from all registrations. Those results expire when the next tick's callbacks end,
including on failure. Keep the resolved handle, not the resolver.

See [deferred creation in a system](ecs-systems.md#deferred-creation-in-a-system)
for the complete two-tick pattern.

## Playback and failures

Recording inside a query is allowed. Playback during an active query or system
phase is rejected before execution and preserves pending commands/results.
Independent standalone buffers execute in the order chosen by the caller.

Once playback starts, operations execute in recording order. An operation failure
is wrapped in `InvalidOperationException` with the zero-based command index,
operation, target and applicable buffer-local type ID; `InnerException` retains
the cause. Playback is not transactional:

1. The completed prefix remains applied.
2. The failing structural operation preserves World invariants.
3. The unexecuted suffix is discarded; commands and payload length are cleared.
4. Successful creation results remain resolvable; skipped creations do not.

In scheduled execution, a tick callback failure discards that tick's pending
commands. A playback failure keeps successful creations from earlier buffers and
the failing buffer for the next tick; later buffers are discarded. Prior value
writes and consumed clock steps remain committed. The frame phase is skipped
for that failed update.

## Implementation

Buffers hold reusable command records, a byte payload array and creation-result
storage. Per-type descriptors dispatch unmanaged payloads without boxed component
values or per-command delegates. Type descriptors are allocated once per type per
buffer. Payloads use the managed size of the type and are in-process data, not a
serialization format. See [Engine internals](structure.md).

Source: [commands](../../modules/simulation/src/MBG.Engine/Ecs/Commands).
