# Span-based batch arithmetic

[Mathematics](../README.md) | [Vectors](vectors.md) | [ECS queries](../../engine/queries.md)

`MBG.Core.Mathematics.Batch` contains `FixedBatch` and `Vec2Fix32Batch`.
Methods read spans and write into caller-owned destinations. They allocate no
output arrays, support exact in-place writes and preserve the corresponding
scalar rounding/wrapping semantics.

## Complete example

```csharp
using MBG.Core.Mathematics.Batch;
using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;

Vec2Fix32[] positions = [new(0, 0), new(10, 0)];
Vec2Fix32[] velocities = [new(2, 0), new(0, 4)];
var deltaTime = Fixed32.FromDouble(0.5);

Vec2Fix32Batch.AddScaled(positions, velocities, deltaTime, positions);
Fixed64[] lengths = new Fixed64[positions.Length];
Vec2Fix32Batch.GetLengths64(positions, lengths);

Console.WriteLine(positions[0]); // Components: 1, 0
Console.WriteLine(positions[1]); // Components: 10, 2
```

## Operations

| Type | Method | Result per element |
| --- | --- | --- |
| `FixedBatch` | `Add`, `Subtract` | Pairwise Fixed32 or Fixed64 arithmetic |
| `FixedBatch` | `Scale` | Fixed32 source × Fixed32 scalar |
| `FixedBatch` | `AddScaled` | Fixed32 left + right × scalar |
| `Vec2Fix32Batch` | `Add`, `Subtract` | Pairwise vectors, or one constant vector applied to all inputs |
| `Vec2Fix32Batch` | `Scale` | Vector × Fixed32 scalar |
| `Vec2Fix32Batch` | `AddScaled` | Vector left + right × Fixed32 scalar |
| `Vec2Fix32Batch` | `Lerp` | Pairwise vectors using one Norm16 weight |
| `Vec2Fix32Batch` | `GetLengths64` | Exact integer-root Length64 results |
| `Vec2Fix32Batch` | `GetDistances64` | Pairwise wide point distances |

Add/subtract/scale/AddScaled wrap on overflow; they are not checked bulk APIs.
Lerp preserves endpoints and uses the scalar Norm16 interpolation contract.
Length/distance outputs are `Span<Fixed64>` rather than vectors.

## Length and overlap rules

- Pairwise inputs must have equal element counts.
- Destination length must be at least the input length; its unused tail is untouched.
- Exact in-place destination equal to either input is supported.
- Shifted overlap is rejected before any write, even if a particular traversal
  direction could have made it safe.
- Reinterpreted overlap is allowed only with identical starting address and equal
  element sizes (for example Vec2Fix32 and Fixed64, both eight bytes).

Slice larger arrays explicitly to express the intended range. Keep ECS-derived
spans within the active query iteration. Reinterpreting an ECS component column
as vectors requires exactly the compatible memory layout; the supplied Position
and Velocity each contain one sequential vector. Additional fields need separate
components or explicit conversion, not the same cast.

## Implementation

Add/subtract operate on integer representation lanes with `Vector<int>` or
`Vector<long>` when accelerated, followed by a scalar tail. Vec2Fix32's sequential
X/Y fields can be viewed as consecutive Fixed32 lanes.

Scale/AddScaled share an AVX2 Q16.16 multiplication kernel. Products widen, shift
right by 16 and narrow with the same unchecked semantics as scalar multiplication.
Fallback and tail paths preserve those semantics. Lerp uses scalar interpolation.

`GetLengths64` uses AVX2 squared components where available and verified integer
square roots. `GetDistances64` uses scalar wide coordinate differences and integer
roots, avoiding an overflowing intermediate vector subtraction.

Source: [batch implementations](../../../modules/foundation/src/MBG.Core/Mathematics/Batch).
