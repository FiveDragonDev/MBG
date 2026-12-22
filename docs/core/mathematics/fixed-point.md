# Fixed32, Fixed64, and FixedMath

[Mathematics and geometry](../README.md) | [Documentation index](../../README.md)

## Representation and ranges

A fixed-point value equals `Raw / 2^FractionalBits`.

| Property | `Fixed32` | `Fixed64` |
| --- | --- | --- |
| Format | Signed Q16.16 | Signed Q32.32 |
| `Raw` type | `int` | `long` |
| Fractional bits | 16 | 32 |
| Resolution | 2⁻¹⁶ | 2⁻³² |
| Range | −32768 to 32768 − 2⁻¹⁶ | −2147483648 to 2147483648 − 2⁻³² |
| `One.Raw` | 65536 | 4294967296 |

`Raw` is the signed scaled integer. Neither type exposes a `Bits` property;
use `unchecked((uint)value.Raw)` or `unchecked((ulong)value.Raw)` when an unsigned
view of those bits is needed. `FromRaw(1)` creates the smallest positive step, not one.

## Construction and conversions

```csharp
using MBG.Core.Mathematics.FixedPoint;

var position = Fixed32.FromInt32(10);
var speed = Fixed32.FromDouble(2.5);
var deltaTime = Fixed32.FromDouble(0.5);
var next = position + speed * deltaTime;

double displayValue = next.ToDouble(); // 11.25
Fixed64 wide = next.ToFixed64();
int whole = Fixed32.FromDouble(-1.75).ToInt32(); // -1
```

- `ToInt32()` / `ToInt64()` truncate toward zero.
- `IntegerPart` uses an arithmetic right shift and rounds down: for −1.75 it is −2,
  while `ToInt32()` is −1. `FractionBits` exposes the low representation bits,
  not a signed fractional value; use `FixedMath.Fraction` for the latter.
- Widening `Fixed32` to `Fixed64` preserves the represented value.
- Narrowing `Fixed64` to `Fixed32` discards low fractional bits by arithmetic shift
  (rounding down), then narrows without range checks.
- Integer factories use unchecked shifts; validate the input range.
- `FromSingle` and `FromDouble` reject NaN/infinity with `ArgumentOutOfRangeException`
  and out-of-range values with `OverflowException`; accepted values truncate toward zero.
- `FromDoubleSaturating` clamps to the type's range, maps infinities to the respective
  bounds, and maps NaN to zero.

## Arithmetic and overflow

Do not use ordinary operators to detect overflow. Use explicit checked methods:

| Operation | Checked variant |
| --- | --- |
| Addition | `AddChecked(a, b)` |
| Subtraction | `SubtractChecked(a, b)` |
| Multiplication | `MultiplyChecked(a, b)` |
| Division | `DivideChecked(a, b)` |

Both types provide these methods. An unrepresentable result throws `OverflowException`; division by zero is invalid.

The fixed-point `+`, `-`, and `*` operators wrap on overflow; fixed-point division
also narrows without range checks. A surrounding `checked(...)` expression does not
replace the explicit checked methods. Overloads with a `float` multiplier or divisor
instead saturate finite results and reject non-finite operands; division by zero throws.

`Fixed32` multiplication shifts the full product by 16 bits and returns `Fixed32`. `Fixed32 / Fixed32` scales the numerator before integer division.

### Full product in Fixed64

```csharp
using MBG.Core.Mathematics.FixedPoint;

var a = Fixed32.FromDouble(1.5);
var b = Fixed32.FromDouble(2.25);
Fixed64 product = Fixed64.FromRaw((long)a.Raw * b.Raw);
```

The product of two Q16.16 values has Q32.32 scaling. Casting to `long` **before multiplication** preserves the full result: an `int` × `int` product fits in `long`. A sum of such products can still overflow.

Neither conversion of both operands to `Fixed64` nor an additional shift is required. `Fixed64.FromRaw(a.Raw * b.Raw)` is incorrect: widening occurs after 32-bit multiplication. Even `One.Raw * One.Raw` exceeds `int`.

`Circle.SqrRadius64` and `Vec2Fix32.SqrLength64` use this technique. To compare against a squared radius:

```csharp
using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;

var center = Vec2Fix32.Zero;
var point = Vec2Fix32.FromInt32(3, 4);
var radius = Fixed32.FromInt32(5);
var radiusSquared = Fixed64.FromRaw((long)radius.Raw * radius.Raw);
bool inside = Vec2Fix32.DistanceSquared(center, point) <= radiusSquared;
```

No square root is required. For arbitrary extreme coordinates, prefer `Circle.Contains`: it rejects points by axis first and does not require the full sum of squares to fit in `Fixed64`.

### Intermediate scaling

| Expression | Result scale | Target-format operation |
| --- | --- | --- |
| `(long)a.Raw * b.Raw`, both Q16.16 | 2³² | Pass to `Fixed64.FromRaw` |
| `(long)a.Raw << 16`, `a` Q16.16 | 2³² | Widen to Q32.32 |
| `wide.Raw >> 16`, `wide` Q32.32 | 2¹⁶ | Check range before casting to `int` |
| `(Int128)x.Raw * y.Raw`, both Q32.32 | 2⁶⁴ | Shift by 32 for Q32.32 |

`Fixed32` multiplication uses a `long` intermediate; `Fixed64` uses `Int128`. Division first shifts the numerator in a wide type. Right-shifting a negative product rounds down; signed integer division truncates toward zero. These paths are not interchangeable when the least significant bit matters.

## FixedMath

`FixedMath` provides operations for `Fixed32` and `Fixed64`:

- `Abs`, `Sign`, `Min`, `Max`, `Clamp`;
- `Floor`, `Ceiling`, `Truncate`, `Round`, `Fraction`;
- `Lerp`, `MoveTowards`;
- `Sqrt`; also `Sqrt64Fast` for `Fixed64`;
- constants `PI32`, `Tau32`, `PI64`, `Tau64`.

`Fraction` uses the remainder operator and can be negative. `Sqrt` uses an integer square-root algorithm with a discrete result; negative inputs are invalid. `Sqrt64Fast` uses `double`.

### Rounding and square-root internals

- `Floor` clears fractional bits; −1.25 becomes −2.
- `Truncate` divides `Raw` by the scale, then multiplies back; −1.25 becomes −1.
- `Round` rounds midpoints away from zero: −1.5 → −2, 1.5 → 2.
- `Ceiling` and `Round` saturate at `MaxValue` if the upper integer is unrepresentable.
- `Abs(MinValue)` throws `OverflowException`: the positive magnitude does not fit in the type.
- `Lerp` computes the difference in a wide type (`long` / `Int128`), does not clamp `t`, and does not check final-result overflow.

Internal `SqrtRaw(UInt128)` estimates the root using `Math.Sqrt((double)value)`, then corrects it with integer comparisons until `r² ≤ value < (r + 1)²`. Floating point supplies the estimate; the final integer root is verified exactly. `Sqrt(Fixed64)` passes `Raw << 32` to this algorithm, retaining Q32.32 result scaling. `Sqrt64Fast` omits this correction.

Source: [Fixed32](../../../src/MBG.Core/Mathematics/FixedPoint/Fixed32.cs), [Fixed64](../../../src/MBG.Core/Mathematics/FixedPoint/Fixed64.cs), [FixedMath](../../../src/MBG.Core/Mathematics/FixedPoint/FixedMath.cs).
