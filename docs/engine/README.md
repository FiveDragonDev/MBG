# MBG.Engine: Simulation Loop

[Documentation index](../README.md) | [System integration example](systems.md)

[Source layout and dependency boundaries](structure.md): where engine code lives
and how ECS, command playback and execution coordination fit together.

[ECS system integration](ecs-systems.md): current system contracts, World access,
end-of-tick command playback and a complete movement/frame example.

[Entity lifetimes](entities.md): entity creation, destruction, generations and iteration.

[ECS world](ecs.md): components, queries, access views and deferred commands.

The engine separates fixed-step state updates from frame updates. One `SimulationHost.Update()` call is a frame and can execute zero, one, or multiple ticks.

## Components

| Component | Responsibility |
| --- | --- |
| `ITimeSource` | Exposes accumulated real time through `Elapsed` |
| `SimulationClock` | Converts time-source deltas into queued ticks |
| `TickRate` | Defines tick frequency and fixed step |
| `TickTime` | Tick number, fixed DeltaTime and simulation Elapsed |
| `FrameTime` | Real FrameDeltaTime, InterpolationAlpha and current SimulationTime |
| `TickSystemContext` | SystemWorld, TickTime time, command writer and deferred creation resolver |
| `FrameSystemContext` | ReadOnlyWorld and FrameTime time |
| `SimulationPolicy` | Stores execution settings |
| `SimulationHost` | Owns system lifecycle, advances the clock and invokes the scheduler |
| `IScheduler` | Controls system phases, calls and structural playback |

## Update sequence

1. The host checks lifecycle/reentrancy and structural access, initializes all systems if needed, then calls `AdvanceClamped(MaxTicksPerFrame)`.
2. The clock reads the time source and accumulates the positive delta above the highest accepted reading.
3. Complete ticks are extracted arithmetically; the remainder is retained and the total queue is capped.
4. The host calls `TryStep` until the queue is empty, passing each `TickTime` to internal `RunTick`. The scheduler creates a `TickSystemContext` for each tick system, runs all tick callbacks, then plays back their command buffers.
5. The host captures `GetSnapshot()` and calls internal `RunFrame(snapshot)` once, even when no tick ran.

The scheduler defines phase order; the host tracks distinct owned instances in
first-registration order for [initialization and disposal](systems.md#session-ownership-and-lifecycle).

## Tick rate and context

`TickRate.Default` specifies 50 ticks per second. Use `new TickRate(frequency)` with a positive integer for other rates; `default(TickRate)` is not a valid operational rate.

| TickTime field | Meaning |
| --- | --- |
| `Tick` | Consumed step count; first step is 1, including a step whose callback later fails |
| `DeltaTime` | Fixed step in seconds, `Fixed64` |
| `Elapsed` | `Tick * DeltaTime`, consumed simulation time; not a successful-callback counter |

`FrameTime` contains `FrameDeltaTime` (real accepted seconds, `Fixed64`),
`InterpolationAlpha` (fractional remainder / fixed step, `Fixed64`) and
`SimulationTime` (the current `TickTime`). Alpha belongs only to presentation.
`InterpolationWeight` converts alpha to `Norm16` for vector and angle interpolation.
The public `FrameTime` constructor rejects alpha outside [0, 1]; clock-generated
alpha is the fractional remainder and is below one.
`FrameDeltaTime` is independent of the number of executed ticks and is not limited
by `MaxTicksPerFrame`. It uses the same single source sample and high-water delta
as clock accumulation. Backward readings yield zero until the old mark is exceeded.
Extremely large real deltas beyond Q32.32 saturate at `Fixed64.MaxValue` for
presentation; clock accumulation still uses the full wide delta and remainder.

The first Update measures from host construction (successful Build for a builder),
not from zero on the source. Explicit Initialize does not sample or rebase time.
Automatic initialization runs before sampling, so its duration is included.
Before any advancement, frame delta and alpha are zero and simulation tick is zero.
After a Tick, playback or Frame exception, the accepted sample and frame delta
remain committed. The next Update measures only new time, even if the previous
frame callback never ran; pending ticks still share its budget. Errors before
successful clock advancement (guards, invalid budget, source failure) leave the
clock sample unchanged. Initialization failure permanently fails the session and
releases systems as described in the lifecycle guide.

`TickRate.DeltaTimeAsDouble` contains `1.0 / TicksPerSecond`. Fixed-point `DeltaTime` is quantized and can differ.

The clock rejects invalid rates, including `default(TickRate)`, with
`ArgumentOutOfRangeException`. `Elapsed` multiplies the raw fixed-point duration
by the tick count using `Int128`, so counts at or above `2^31` are supported when
the final result fits Q32.32. An unrepresentable result throws `OverflowException`
with an elapsed-time diagnostic. `TryStep` checks the next context before committing
the step; a range error leaves the tick counter and pending queue unchanged.

For visual interpolation, the application stores previous and current states and uses `context.Time.InterpolationAlpha` in Frame as the blend factor. The host does not store states automatically.

## Time sources

- `StopwatchTimeSource` provides real-time measurement. Call `Start()` after construction; the constructor does not start the stopwatch.
- The builder's default source is an already-started stopwatch. Explicitly supplied sources are never started, stopped or reset by builder/host.
- `ManualTimeSource` supports setting `Elapsed` or calling `Advance(TimeSpan)` for controlled-time scenarios.

The clock captures the initial `Elapsed` at construction and maintains a **high-water
mark**. Readings at or below that mark produce no new ticks and do not lower the
mark or change the fractional remainder. Only time above the mark is accumulated.
This applies equally to manual backward adjustments and `StopwatchTimeSource.Reset()`:
after a reset, accumulation resumes only after the source passes the old mark.
Construct a new clock/host to start a new timeline immediately. Previously queued
steps can still run while the source is below the mark.

## Workload limits

| Setting | Default | Behavior |
| --- | --- | --- |
| `MaxTicksPerFrame` | `5` | Limits total queued steps executed per host update |

`AdvanceClamped` caps the **total** pending queue, including steps left after a
failed update. Existing steps consume the budget first; lowering the limit also
drops existing steps above the new limit. Excess whole ticks are discarded,
while the fractional remainder is preserved. Their time is excluded from
`TickTime.Elapsed`. Supply a strictly positive limit: the property setter does
not validate it, but `AdvanceClamped` throws `ArgumentOutOfRangeException` for zero
or negative values before advancing time.

The host advances the clock on every
update. Skipping host updates while a time source continues running causes the
next update to include that elapsed interval and apply the tick limit.

Both advancement methods use a constant number of integer operations, independent
of missed tick count. Source subtraction, conversion to Q32.32 raw units, and
quotient/remainder calculation use `Int128`, supporting the full `TimeSpan` source
range without intermediate duration overflow. `Advance()` throws `OverflowException`
if its new count exceeds `Int32.MaxValue` or queue addition exceeds `UInt64.MaxValue`;
its state and high-water mark remain unchanged, allowing retry with `AdvanceClamped`.
Clamped advancement limits the wide count before narrowing it.

The host captures the budget at the start of advancement. If a system throws, the
step already consumed by `TryStep` and component changes are not rolled back; the
remaining queue participates in the next update's budget. Frame systems are not
called after a tick failure.

A frame callback failure skips the remaining frame systems. It does not roll back
completed ticks or playback. See [system failure behavior](ecs-systems.md).

## Timing precision

`Fixed64.FromTimeSpan` converts durations to Q32.32 seconds using integer arithmetic truncated toward zero. Within the representable range, conversion error is less than one least significant bit (`2^-32` seconds). At 50 Hz, a 20 ms interval and `TickRate.DeltaTime` have identical `Raw = 85 899 345`: advancing the source by this interval creates one new tick.

Each source delta is converted separately, so truncation errors can accumulate across repeated advances. Account for step quantization and accumulator remainder in checks.

When using `SimulationClock` directly, call `Advance` or `AdvanceClamped`, then consume available steps through `TryStep`. `AdvanceClamped` retains previous queued ticks only within the total limit, even when the source has not advanced.

## SimulationClock state internals

| Field | Contents | Updated |
| --- | --- | --- |
| `_lastReal` | Highest accepted time-source reading | In the constructor and successful advancement above the mark |
| `_accumulator` | Time remainder in `Fixed64` | In advancement: wide integer quotient/remainder calculation |
| `_pendingTicks` | Allocated but unexecuted steps | In `Advance`, limit clamping, and `TryStep` |
| `_tick` | Consumed step count | Only on successful `TryStep` |

`Advance()` and `AdvanceClamped()` return the number of **newly** allocated steps, not total queue length. `TryStep()` neither reads time nor changes the accumulator remainder. Each tick has distinct `Tick` and `Elapsed` values. A successful `TryStep` consumes a step before systems execute, so `Tick` includes a step whose system subsequently throws.

Each `Current` access constructs a new `TickTime` from `_tick` and the step. Reading `Current` does not advance the simulation.

`IClock.GetSnapshot()` returns `FrameTime`, combining the latest accepted real delta,
remainder and current simulation time without reading the source. Unlike the live
clock, a captured value does not change as later ticks complete.

### TimeSpan conversion scale

`TimeSpan` has 10 000 000 ticks per second. For durations within `Fixed64` range, conversion is equivalent to this formula with a mathematically unbounded intermediate product:

```text
converted.Raw = trunc(timeSpan.Ticks * 2^32 / 10 000 000)
```

`trunc` means truncation toward zero, including negative intervals. One second converts exactly: `Raw = 4 294 967 296`. There is no preliminary rounding of a single `TimeSpan` tick's duration.

For `int.MinValue < time.Ticks < int.MaxValue`, the fast path shifts the tick count by 32 bits and divides by ticks per second. Other intervals convert whole seconds and remaining ticks separately to avoid intermediate-shift overflow. The method neither checks the final duration against Q32.32 range nor saturates.

Source: [Runtime](../../modules/simulation/src/MBG.Engine/Runtime), [Timing](../../modules/simulation/src/MBG.Engine/Timing), [Scheduling](../../modules/simulation/src/MBG.Engine/Scheduling).
