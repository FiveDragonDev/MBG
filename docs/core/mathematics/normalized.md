# Norm16 Normalized Values

[Mathematics and geometry](../README.md) | [Documentation index](../../README.md)

`Norm16` stores a fraction in **[0, 1]** using 16 bits. Use it for weights, progress, and blend parameters.

## Representation

`Bits` is a `ushort`. Zero is encoded as `0`, one as `65535`; the step is `1 / 65535`. Exact 0.5 is not representable; `Norm16.Half` uses `32767`.

## Construction

```csharp
using MBG.Core.Mathematics.Normalized;

var weight = Norm16.FromDouble(0.75);
var bounded = Norm16.FromDoubleSaturating(1.2); // One
var remainder = Norm16.OneMinus(weight);

Console.WriteLine(weight.ToDouble());
```

| Input | `FromDouble` / `FromSingle` | `FromDoubleSaturating` |
| --- | --- | --- |
| Within [0, 1] | Quantize to 16 bits | Quantize to 16 bits |
| Finite, out of range | `OverflowException` | Nearest bound |
| NaN | `ArgumentOutOfRangeException` | Zero |
| Infinity | `ArgumentOutOfRangeException` | Zero or one according to sign |

Factories also accept `decimal`, `bool`, `Fixed32`, `Fixed64`, and raw bits. Fixed-point factories require values in [0, 1].

`FromRatio(long numerator, long denominator)` constructs a weight entirely with integers.
It requires `0 <= numerator <= denominator` and a positive denominator, rounds down,
and supports the full positive `long` range without intermediate overflow.

## Interpolation pipeline

`FixedMath.Lerp` (both fixed types), `Vec2Fix32.Lerp`, `Vec2Fix32Batch.Lerp`, and
`Angle32.Lerp` accept `Norm16` directly. There is no intermediate Q16.16 weight conversion.
Scalar and vector interpolation use a widened weighted sum, truncate the final result
toward zero, and preserve endpoints even across the full signed value range.

The engine exposes `FrameTime.InterpolationWeight` alongside its Q32.32
`InterpolationAlpha`. Frame construction validates that alpha is in [0, 1].

```csharp
var weight = frameTime.InterpolationWeight;
var position = Vec2Fix32.Lerp(previousPosition, currentPosition, weight);
var angle = Angle32.Lerp(previousAngle, currentAngle, weight);
```

`Norm16` remains the compact weight format. A future `Norm32` should be introduced
for measured precision needs (especially Q32.32 interpolation), rather than replacing
16-bit storage solely to match CPU lane widths. UNORM16 and UNORM32 both have odd
denominators and neither represents exactly one half.

## Arithmetic

- Addition saturates at one.
- Subtraction saturates at zero.
- Multiplication preserves the fraction range.
- Division clamps the result to one; division by zero throws.
- `OneMinus` computes the complement to one.

This differs from unchecked [Fixed32 and Fixed64](fixed-point.md) arithmetic. Format conversions may introduce quantization; arbitrary conversion chains need not preserve bits.

## Conversion internals

`FromDouble` multiplies by 65535 and calls `Math.Round` with midpoint rounding to even. `FromFixed32` computes `(Raw * 65535) >> 16`, discarding low bits. The same source value passed through different formats can therefore produce adjacent `Bits` values.

Conversion to `Fixed32` uses `Bits` as `Raw`, except for one: `65535` maps to `65536`. This is a fast mapping between similar grids, not an exact evaluation of `Bits / 65535` in Q16.16. Conversion to `Fixed64` uses `Bits * 65537`, also with a correction for one.

`OneMinus` uses the bitwise complement of a `ushort`: `65535 − Bits`. Use it to preserve an exact complementary pair on the `Norm16` grid without conversion through `double`.

Source: [Norm16](../../../modules/foundation/src/MBG.Core/Mathematics/Normalized/Norm16.cs).
