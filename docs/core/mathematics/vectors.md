# Vec2Fix32 Vectors

[Mathematics and geometry](../README.md) | [Documentation index](../../README.md)

`Vec2Fix32` is an immutable pair of `Fixed32` components, `X` and `Y`. It represents points, displacements, velocities, or directions; the application defines the semantics.

## Construction and movement

```csharp
using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;

var position = Vec2Fix32.FromInt32(0, 0);
var target = Vec2Fix32.FromInt32(3, 4);
var next = Vec2Fix32.MoveTowards(position, target, Fixed32.One);
Fixed64 distance = Vec2Fix32.Distance(position, target); // 5
```

Factories: `FromInt32`, `FromDouble`, `FromSingle`, `FromSystemVector2`, `FromAngle`, `FromPolar`. For two existing `Fixed32` values, use `new Vec2Fix32(x, y)`.

## Lengths and distances

| API | Result | Behavior |
| --- | --- | --- |
| `SqrLength` | `Fixed32` | Squared length in the narrow format |
| `SqrLength64` | `Fixed64` | Wide squared length with overflow checks |
| `Length` | `Fixed32` | Length with checked narrowing |
| `Length64` | `Fixed64` | Integer square root |
| `Length64Fast` | `Fixed64` | Computed using `double` |
| `DistanceSquared(a, b)` | `Fixed64` | Squared distance with overflow checks |
| `Distance(a, b)` | `Fixed64` | Square root with wide integer intermediates |
| `DistanceFast(a, b)` | `Fixed64` | Approximation using `double` |

Squared distances often suffice for comparisons. `Fixed64` also has a finite range: `DistanceSquared` and `SqrLength64` can throw `OverflowException` at extreme coordinates.

## Operations

### Typed angles and wider arithmetic

- `Angle` returns the direction as `Angle32`; zero maps to zero.
- `Rotate(value, Angle32)` rotates counter-clockwise. Cardinal rotations are exact;
  other angles use `Math.SinCos`. Unrepresentable components throw.
- `Dot64` / `Cross64` retain the full Q32.32 products and check the final range.
- `Min` / `Max` select component-wise bounds; index `0` is X and index `1` is Y.
- Checked vector addition, subtraction, negation, `Fixed32` multiplication/division,
  and integer (`int`) multiplication throw on component overflow.
- `Lerp(a, b, Norm16)` uses widened integer weighted sums with exact endpoints,
  truncating the result toward zero. It handles the full component range.

### Batch operations and SIMD

`Vec2Fix32Batch` exposes `Add`, `Subtract`, `Scale`, `AddScaled`, and `Lerp` over
`ReadOnlySpan<Vec2Fix32>` inputs and a `Span<Vec2Fix32>` destination, without allocations.
Add/subtract use `Vector<int>` when hardware acceleration is available, preserving
scalar wrapping semantics, with a scalar tail/fallback. Scale and AddScaled share
an AVX2 Q16.16 multiplication kernel with `FixedBatch`. Lerp uses the scalar path.

`GetLengths64(source, destination)` computes exact wide lengths, using AVX2 for
the squared components and an integer square root for each result.
`GetDistances64(left, right, destination)` uses scalar wide differences and integer
square roots, including at extreme coordinates. Both write `Fixed64` results.

`FixedBatch` (in `MBG.Core.Mathematics.FixedPoint`) provides batch Add/Subtract for
`Fixed32` and `Fixed64`, plus Scale/AddScaled for `Fixed32`, with wrapping semantics.
Batch implementations live together in `modules/foundation/src/MBG.Core/Mathematics/Batch`; public
namespaces remain alongside their corresponding numeric types.

Input lengths must match. The destination must be large enough; its extra elements
are untouched. Exact in-place writes are supported. Shifted input/output overlaps
are rejected before any writes. Reinterpreted in-place output requires equal element
sizes (as with `Vec2Fix32` and `Fixed64`). The implementation uses the existing sequential
8-byte vector layout, so contiguous ECS component spans can use the same API.

```csharp
Vec2Fix32Batch.Add(positions, displacements, positions);
Vec2Fix32Batch.Lerp(previousPositions, currentPositions, frameTime.InterpolationWeight, renderedPositions);
```

Scalar multiplication (both orders) and vector/scalar division accept `Fixed32`,
`Fixed64`, `int`, `uint`, `long`, `ulong`, `float`, and `double`.
The result is always `Vec2Fix32`:

- `Fixed64` scaling computes in Q32.32 and narrows with overflow checking;
  discarded fractional bits round down. This supports `velocity * deltaTime`
  without first reducing the precision of the time step.
- Integer scalars use integer arithmetic; multiplication wraps on overflow.
- `float` / `double` scaling saturates components and rejects non-finite scalars.
- Division by zero throws.

```csharp
var velocity = Vec2Fix32.FromInt32(3, -6);
var deltaTime = Fixed64.FromDouble(0.5);
Vec2Fix32 displacement = velocity * deltaTime; // (1.5, -3)
```

- `Dot`, `Cross` — dot and 2D cross products; return `Fixed32`.
- `Normalized` — normalization using `double`; zero remains zero.
- `Perpendicular` — perpendicular vector `(-Y, X)`.
- `Project` — vector projection; projection onto zero returns zero.
- `Reflect` — reflection; pass a unit normal for geometric reflection.
- `Lerp` — interpolation; `LerpClamped` clamps the parameter to [0, 1].
- `MoveTowards` — step-limited movement toward a target; `ClampMagnitude` — length limiting. Negative limits are invalid.

`FromSystemVector2` and `ToSystemVector2` convert to and from `System.Numerics.Vector2`, crossing the floating-point representation boundary.

## Implementation details

**Extreme coordinate differences.** `b - a` first constructs a `Vec2Fix32`, so subtraction can overflow before length evaluation. `Distance(a, b)` widens coordinates to `long` before subtraction, then sums squares in `UInt128`. Use it instead of `(b - a).Length` for point distances. Similarly, prefer `Ray2.FromPoints(a, b)` to `FromOriginDirection(a, b - a)` over wide coordinate ranges.

**Length may exceed Fixed32.** Valid `Fixed32` components can produce a length above its maximum. `Length64` retains the wide result; `Length` checks narrowing and may throw.

**Projection without normalization.** `Project(value, onto)` computes `onto * dot(value, onto) / dot(onto, onto)` with `Int128` intermediates. Prior normalization is unnecessary and adds a square root and error. Zero `onto` returns `Zero`.

**MoveTowards without overshoot.** The method first compares squared distance with the squared step limit. If reachable, it returns the target; otherwise, it scales the direction using a wide square root. The final step reaches the target exactly.

**Pack is a memory representation.** `Pack`, `Unpack`, and the `ulong` constructor use `Unsafe.BitCast` on a two-`Fixed32` struct. This is not a portable serialization format; specify byte order explicitly for storage or transport.

Next: [geometric primitives](../geometry/README.md). Source: [Vec2Fix32](../../../modules/foundation/src/MBG.Core/Mathematics/Vectors/Vec2Fix32.cs).
