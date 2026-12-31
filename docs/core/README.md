# MBG.Core: Mathematics and Geometry

[Documentation index](../README.md)

Core provides value types and operations usable without `MBG.Engine`.

## Type selection

| Use case | Type | Details |
| --- | --- | --- |
| Compact fixed-point value | `Fixed32` | [Fixed-point numbers](mathematics/fixed-point.md) |
| Wider range and intermediate results | `Fixed64` | [Fixed-point numbers](mathematics/fixed-point.md) |
| Cyclic angle | `Angle32` | [Angles](mathematics/angles.md) |
| Fraction from 0 to 1 | `Norm16` | [Normalized values](mathematics/normalized.md) |
| 2D point, velocity, or direction | `Vec2Fix32` | [Vectors](mathematics/vectors.md) |
| Regions and geometric queries | `AABB2`, `Circle`, `Ray2`, `Seg2` | [Geometry](geometry/README.md) |

## General rules

1. Use `FromInt32`, `FromDouble`, and similar factories for numeric values. `FromRaw` and `FromBits` accept internal representations.
2. Define application units: numeric and geometry types do not distinguish meters, pixels, or other coordinate units.
3. Select result widths for intermediate products and squares.
4. Callers of `Unsafe` methods must enforce invariants.
5. Conversion to `double`, `float`, or `Vector2` is useful at the rendering boundary but changes the numeric model.

Source: [Mathematics](../../modules/foundation/src/MBG.Core/Mathematics), [Geometry](../../modules/foundation/src/MBG.Core/Geometry).
