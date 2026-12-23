# Technical Reference

[Repository index](../README.md)

## Structure and dependencies

For a first session, start with the [runnable ECS example](engine/ecs-systems.md#complete-example),
then read [system lifecycle](engine/systems.md) and [World access](engine/ecs.md).
For API upgrades, see [migration](engine/migration.md).

- [Projects and dependencies](architecture/README.md) — assembly references, external packages, engine call chain.

## Numeric types

| Page | Scope |
| --- | --- |
| [Core overview](core/README.md) | Type selection, units, representation rules |
| [Fixed32 / Fixed64 / FixedMath](core/mathematics/fixed-point.md) | Q formats, intermediate products, overflow, rounding, square roots |
| [Angle32](core/mathematics/angles.md) | Cyclic representation, shortest arc, trigonometry |
| [Norm16](core/mathematics/normalized.md) | Fraction quantization, saturation, conversions |
| [Vec2Fix32](core/mathematics/vectors.md) | Lengths, distances, normalization, wide intermediates |

## Geometry and execution

- [Geometry queries](core/geometry/README.md) — primitive factories, intersections, tolerances, algorithms, edge cases.
- [Game module](game/README.md) — movement, gravity, units and system registration.
- [Clock and simulation loop](engine/README.md) — clock state, snapshots, update order, tick limit, timing error.
- [Systems and scheduler](engine/systems.md) — call contracts, implementation example, state interpolation.
- [ECS system integration](engine/ecs-systems.md) — command writers, deferred results, playback barriers, complete example.
- [ECS world](engine/ecs.md) — components, archetypes, queries, access views and structural commands.
- [Entity lifetimes](engine/entities.md) — handles, generations, reuse and iteration.
- [Engine source layout](engine/structure.md) — implementation responsibilities and dependency boundaries.

Build, test, demo and benchmark commands are in the [repository README](../README.md#build-and-run).

Pages document the current implementation: data format → operation semantics → examples and usage → limitations. Source links accompany the relevant contracts.
