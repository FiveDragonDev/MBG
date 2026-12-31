# Mathematics and geometry

[Documentation index](../README.md)

Core provides value types and operations usable without `MBG.Engine`.

Start with a numeric representation, choose units, then select scalar, vector or
shape operations. Geometry uses the same fixed-point coordinate model as vectors.

## Type selection

| Use case | Type | Details |
| --- | --- | --- |
| Compact fixed-point value | `Fixed32` | [Fixed-point numbers](mathematics/fixed-point.md) |
| Wider range and intermediate results | `Fixed64` | [Fixed-point numbers](mathematics/fixed-point.md) |
| Cyclic angle | `Angle32` | [Angles](mathematics/angles.md) |
| Fraction from 0 to 1 | `Norm16` | [Normalized values](mathematics/normalized.md) |
| 2D point, velocity, or direction | `Vec2Fix32` | [Vectors](mathematics/vectors.md) |
| Regions and geometric queries | `AABB2`, `Circle`, `Ray2`, `Seg2` | [Geometry](geometry/README.md) |
| Contiguous arrays or component columns | `FixedBatch`, `Vec2Fix32Batch` | [Batch operations](mathematics/batch.md) |

## First calculation

```csharp
using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;

var position = Vec2Fix32.FromInt32(1, 2);
var velocity = Vec2Fix32.FromInt32(3, 0);
var seconds = Fixed64.FromDouble(0.5);
var next = position + velocity * seconds;
Console.WriteLine(next); // Components: 2.5, 2
```

`Vec2Fix32 * Fixed64` keeps the wider scalar calculation before checked narrowing
to vector components. The final vector still has Q16.16 precision. For long-lived
accumulations requiring Q32.32 storage, use `Fixed64` components directly.

## Namespaces

| Namespace under `MBG.Core` | Types |
| --- | --- |
| `Mathematics.FixedPoint` | `Fixed32`, `Fixed64`, `FixedMath` |
| `Mathematics.Vectors` | `Vec2Fix32` |
| `Mathematics.Angles` | `Angle32` |
| `Mathematics.Normalized` | `Norm16` |
| `Mathematics.Batch` | `FixedBatch`, `Vec2Fix32Batch` |
| `Geometry` | `AABB2`, `Circle`, `Ray2`, `Seg2` |

## General rules

1. Use `FromInt32`, `FromDouble`, and similar factories for numeric values. `FromRaw` and `FromBits` accept internal representations.
2. Define application units: numeric and geometry types do not distinguish meters, pixels, or other coordinate units.
3. Select result widths for intermediate products and squares.
4. Callers of `Unsafe` methods must enforce invariants.
5. Conversion to `double`, `float`, or `Vector2` is useful at the rendering boundary but changes the numeric model.

Ordinary fixed-point arithmetic wraps on overflow; checked variants validate
representability. A wider result does not make all sums/products unbounded.
Normalization and trigonometry use floating-point operations internally; choose
methods according to their documented accuracy and overflow behavior, rather than
assuming every operation is integer-only because its inputs are fixed-point.

Source: [Mathematics](../../modules/foundation/src/MBG.Core/Mathematics), [Geometry](../../modules/foundation/src/MBG.Core/Geometry).
