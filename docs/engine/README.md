# MBG.Engine: Simulation Loop

[Source layout and dependency boundaries](structure.md): where engine code lives
and how ECS, command playback and execution coordination fit together.

[ECS system integration](ecs-systems.md): current system contracts, World access,
end-of-tick command playback and a complete movement/frame example.

[Documentation index](../README.md) | [System integration example](systems.md)

[Entity lifetimes](entities.md): entity creation, destruction, generations and iteration.

[ECS world](ecs.md): components, queries, access views and deferred commands.

The engine separates fixed-step state updates from frame updates. One `SimulationHost.Update()` call is a frame and can execute zero, one, or multiple ticks.

## Components

| Component | Responsibility |
| --- | --- |
| `ITimeSource` | Exposes accumulated real time through `Elapsed` |
| `SimulationClock` | Converts time-source deltas into queued ticks |
| `TickRate` | Defines tick frequency and fixed step |
| `TickContext` | Describes current simulation time |
| `ClockSnapshot` | Immutable clock value passed to frame systems |
| `SimulationPolice` | Stores execution settings |
| `SimulationHost` | Advances the clock and invokes the scheduler |
| `IScheduler` | Controls system phases, calls and structural playback |

`SimulationPolice` is the exact name in the current API.

## Update sequence

1. The host rejects recursive updates and checks structural access, then calls `AdvanceClamped(MaxTicksPerFrame)`.
2. The clock reads the time source and accumulates the positive delta from the previous reading.
3. Complete ticks are extracted from the accumulator; the remainder is retained.
4. The host calls `TryStep` until the queue is empty, passing the world and each context to `RunTick`. The sequential scheduler runs all tick systems, then plays back their command buffers.
5. The host captures `GetSnapshot()` and calls `RunFrame(World, snapshot)` once, even when no tick ran.

The `IScheduler` implementation defines system order. The host has no system list.

## Tick rate and context

`TickRate.Default` specifies 50 ticks per second. Use `new TickRate(frequency)` with a positive integer for other rates; `default(TickRate)` is not a valid operational rate.

| TickContext field | Meaning |
| --- | --- |
| `Tick` | Completed tick count; the first completed tick is 1 |
| `DeltaTime` | Fixed step in seconds, `Fixed64` |
| `Elapsed` | `Tick * DeltaTime`, completed simulation time |
| `Alpha` | Accumulator remainder as a step fraction, clamped to [0, 1] |

`TickRate.DeltaTimeAsDouble` contains `1.0 / TicksPerSecond`. Fixed-point `DeltaTime` is quantized and can differ.

For visual interpolation, the application stores previous and current states and uses `clock.Current.Alpha` as the blend factor. The host does not store states automatically.

## Time sources

- `StopwatchTimeSource` provides real-time measurement. Call `Start()` after construction; the constructor does not start the stopwatch.
- `ManualTimeSource` supports setting `Elapsed` or calling `Advance(TimeSpan)` for controlled-time scenarios.

The clock captures the initial `Elapsed` at construction. Zero and negative deltas produce no new ticks; advance the source monotonically during normal execution.

## Workload limits

| Setting | Default | Behavior |
| --- | --- | --- |
| `MaxTicksPerFrame` | `5` | Limits new ticks retained after advancement |

`AdvanceClamped` drops excess **new** ticks. Their time is excluded from
`TickContext.Elapsed`. Supply a strictly positive limit: the property setter does
not validate it, but `AdvanceClamped` throws `ArgumentOutOfRangeException` for zero
or negative values before advancing time.

`IsSimulationPaused`, `TimeScale` and `DropExcessTicks` are commented out in the
current source and are not public settings. The host advances the clock on every
update. Skipping host updates while a time source continues running causes the
next update to include that elapsed interval and apply the tick limit.

The limit reduces system calls, but `Advance()` still iterates over all accumulated complete steps. It does not guarantee constant processing time for large time jumps.

## Timing precision

`Fixed64.FromTimeSpan` converts durations to Q32.32 seconds using integer arithmetic truncated toward zero. Within the representable range, conversion error is less than one least significant bit (`2^-32` seconds). At 50 Hz, a 20 ms interval and `TickRate.DeltaTime` have identical `Raw = 85 899 345`: advancing the source by this interval creates one new tick.

Each source delta is converted separately, so truncation errors can accumulate across repeated advances. Account for step quantization and accumulator remainder in checks.

When using `SimulationClock` directly, call `Advance` or `AdvanceClamped`, then consume available steps through `TryStep`. `AdvanceClamped` does not clear previously queued ticks.

## SimulationClock state internals

| Field | Contents | Updated |
| --- | --- | --- |
| `_lastReal` | Last time-source reading | In the constructor and every `Advance`, even for nonpositive deltas |
| `_accumulator` | Time remainder in `Fixed64` | In `Advance`: add delta and subtract complete steps |
| `_pendingTicks` | Allocated but unexecuted steps | In `Advance`, limit clamping, and `TryStep` |
| `_tick` | Completed step count | Only on successful `TryStep` |

`Advance()` returns the number of **newly** allocated steps, not total queue length. `TryStep()` neither reads time nor changes the accumulator remainder. All ticks consumed after one `Advance` therefore share `Alpha` but have distinct `Tick` and `Elapsed` values.

Each `Current` access constructs a new `TickContext` from `_tick`, the step, and the remainder. Reading `Current` does not advance the simulation.

`IClock.GetSnapshot()` captures that context in a `ClockSnapshot`. Unlike the live
clock, a captured snapshot does not change as later ticks complete.

### TimeSpan conversion scale

`TimeSpan` has 10 000 000 ticks per second. For durations within `Fixed64` range, conversion is equivalent to this formula with a mathematically unbounded intermediate product:

```text
converted.Raw = trunc(timeSpan.Ticks * 2^32 / 10 000 000)
```

`trunc` means truncation toward zero, including negative intervals. One second converts exactly: `Raw = 4 294 967 296`. There is no preliminary rounding of a single `TimeSpan` tick's duration.

For `int.MinValue < time.Ticks < int.MaxValue`, the fast path shifts the tick count by 32 bits and divides by ticks per second. Other intervals convert whole seconds and remaining ticks separately to avoid intermediate-shift overflow. The method neither checks the final duration against Q32.32 range nor saturates.

Source: [Runtime](../../src/MBG.Engine/Runtime), [Timing](../../src/MBG.Engine/Timing), [Scheduling](../../src/MBG.Engine/Scheduling).
