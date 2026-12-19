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

Source: [Norm16](../../../src/MBG.Core/Mathematics/Normalized/Norm16.cs).
