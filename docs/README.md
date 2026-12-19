# Technical Reference

[Repository index](../README.md)

## Structure and dependencies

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
- [Clock and simulation loop](engine/README.md) — clock state, update order, tick limit, pause, timing error.
- [Systems and scheduler](engine/systems.md) — call contracts, implementation example, state interpolation.

Pages document the current implementation: data format → operation semantics → examples and usage → limitations. Source links accompany the relevant contracts.
