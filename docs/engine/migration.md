# Migrating to the session API

[Engine](README.md) | [Runnable movement and creation examples](ecs-systems.md)

| Earlier usage | Current API |
| --- | --- |
| Tick/Frame with separate world, time and command arguments | `Tick(in TickSystemContext)` / `Frame(in FrameSystemContext)` |
| `TickContext`, `ClockSnapshot` | `TickTime`, `FrameTime`; access through `context.Time` |
| World passed to a system just to construct queries | Static `QueryDescription.Create().WithAll<T>().Without<U>().Build()` |
| World-bound Query/QueryBuilder | `context.World.Query(description)`; world owns the compiled cache |
| Simple required-component filters | `context.World.Query<T>()`, `Query<T1,T2>()`, `Query<T1,T2,T3>()` |
| `CreateEntity`, `DestroyEntity` | `Create`, `Destroy` |
| World `Get` / `GetRef` | Explicit `Read<T>` / `Write<T>`; `Set<T>` replaces an existing value |
| Create empty, then Add initial components | `Create(value1, value2, value3)` (one to three components) |
| System performs playback | Record through `context.Commands`; scheduler plays back after all tick callbacks |
| Systems disposed independently of their host | Successful Build transfers ownership; dispose the host once via `using` |
| Manual host wiring | `SimulationHost.CreateBuilder().WithTickRate(50).AddSystem(system).Build()` |
| Public storage `Chunk.GetRef` | Use World access or leased query chunks; raw storage writes are internal |

## Lifetimes at a glance

- Descriptions are immutable and world-independent. Query enumerables retain their
  world-local compiled query; they can be traversed again and see current storage.
- An enumerator holds a structural guard until disposed, even after MoveNext returns
  false. Prefer `foreach`; dispose manual enumerators. Do not copy active enumerators.
- Query chunks are valid while their iteration lease is active. Returned spans and
  refs cannot be revoked; use them during iteration only. World component refs and
  location snapshots expire on structural change.
- System access and command writers must not escape their callbacks. Frame's
  read-only view is live, not a snapshot. Capturing an unrestricted World or a writable
  ref does not turn it into read-only data; this is a cooperating single-threaded API.
- Value writes are immediate. Commands, including deferred Set, become visible at
  end-of-tick playback. Structural operations through a captured World are guarded
  during initialization, tick, frame and query iteration.
- A resolver exposes the previous tick's creations only during the next tick;
  it expires when tick callbacks finish, including on failure. Keep resolved handles
  and check `IsAlive`. Tickets used as command targets are buffer/batch-local.
- Tick exceptions discard commands but retain value writes and consumed time.
  Playback is ordered, not transactional; an applied prefix remains after failure.
  See [failure behavior](ecs-systems.md) and [ownership](systems.md#session-ownership-and-lifecycle).

Tick delta is fixed simulation time. Frame delta is accepted real time, independent
of tick count. The positive `MaxTicksPerFrame` budget includes previously pending
steps; excess whole steps are dropped, fractional time retained. See [timing](README.md).
