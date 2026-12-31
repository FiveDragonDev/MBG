# Angle32 Angles

[Mathematics and geometry](../README.md) | [Documentation index](../../README.md)

## Full-turn representation

`Angle32` stores an angle as a `uint`: one full turn spans 2³² steps. Addition and subtraction wrap at the turn boundary.

Use `FromDegrees` and `FromRadians` for numeric input. `FromBits` accepts the internal representation. Constants: `Zero`, `QuarterTurn`, `HalfTurn`, `ThreeQuarterTurn`.

## Shortest arc

```csharp
using MBG.Core.Mathematics.Angles;

var from = Angle32.FromDegrees(350.0);
var to = Angle32.FromDegrees(10.0);
var middle = Angle32.Lerp(from, to, 0.5f);

Console.WriteLine(middle.ToDegrees()); // Near the 0° / 360° boundary
```

`ShortestDifference(from, to)` returns a signed `int` offset in internal turn steps, not degrees or radians. `Lerp` follows this offset along the shortest arc. Half-turn ties follow the negative arc.

`Lerp` accepts either `float` or `Norm16`. The normalized overload uses integer arithmetic,
preserves both endpoints exactly, and truncates its signed offset toward zero.
`MoveTowards(from, to, maxDelta)` advances on the shortest arc without overshooting;
`maxDelta` must be at most `HalfTurn`.

Vectors expose `Angle` (zero maps to zero), `Rotate(vector, angle)`, and `FromAngle(angle)`.
`Ray2.FromOriginAngle` constructs a ray from a typed direction angle.

## Conversions and trigonometry

| Operation | API |
| --- | --- |
| Convert to degrees | `ToDegrees()`, `ToDegreesF()` |
| Convert to radians | `ToRadians()`, `ToRadiansF()` |
| Convert to fixed-point radians | `ToFixed32()`, `ToFixed64()` |
| Evaluate trigonometric functions | `Angle32.Sin`, `Cos`, `Tan`, `SinCos` |

Trigonometric functions return `double` and use `System.Math`. `FromFixed32` and `FromFixed64` accept radians. `Angle32` represents a position on a circle; it does not track completed turns.

See also: [vectors and directions](vectors.md), [Angle32 source](../../../modules/foundation/src/MBG.Core/Mathematics/Angles/Angle32.cs).
