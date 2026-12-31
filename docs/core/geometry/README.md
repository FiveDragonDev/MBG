# 2D Geometry

[Mathematics and geometry](../README.md) | [Documentation index](../../README.md)

Primitives use `Vec2Fix32` coordinates and `Fixed32` scalar parameters. See [numeric ranges](../mathematics/fixed-point.md) and [vectors](../mathematics/vectors.md).

## Primitive selection

| Type | Representation | Primary factories |
| --- | --- | --- |
| `AABB2` | Axis-aligned rectangle | `FromMinMax`, `FromCorners`, `FromCenterSize` |
| `Circle` | Center and radius | `FromCenterRadius` |
| `Ray2` | Ray origin and direction | `FromOriginDirection`, `FromPoints` |
| `Seg2` | Segment between two points | `FromPoints` |

## AABB2

`FromCorners(a, b)` orders corner coordinates. `FromMinMax` requires ordered bounds. `Empty` is a sentinel for accumulating bounds with `Expand` or `Union`.

Operations:

- `Contains` — point, rectangle, or circle containment;
- `Intersects` — intersection with an AABB or circle;
- `Intersection` / `TryGetIntersection` — intersection region of two AABBs;
- `Clamp` — nearest point within bounds;
- `Translate`, `Scale`, `Expand`, `Shrink`, `Union` — transformations and union.

## Circle

`FromCenterRadius` requires a **strictly positive** radius. `Circle.Unit` has radius **0.5**. `Bounds` returns the enclosing AABB.

Use `Contains` and `Intersects` for queries. Squared radius and area have narrow and wide variants: `SqrRadius` / `SqrRadius64`, `Area` / `Area64`. Wide results remain limited by their type's range.

## Ray2 and Seg2

- `Ray2.FromOriginDirection` rejects zero directions and normalizes nonzero directions.
- `FromOriginDirectionUnsafe` stores the direction unchanged; the caller must ensure validity and unit length.
- `Ray2.PointAt(t)` computes `Origin + Direction * t`; for a normalized ray, `t` represents distance within representation precision.
- `Seg2.PointAt(t)` returns `A` at 0 and `B` at 1. It does not clamp `t` to this range.
- Ray and segment `Contains(point, tolerance)` require a nonnegative tolerance in coordinate units. `Circle` and `AABB2` use other `Contains` overloads without this parameter.

## Ray–box intersection example

```csharp
using MBG.Core.Geometry;
using MBG.Core.Mathematics.Vectors;

var box = AABB2.FromCorners(
    a: Vec2Fix32.FromInt32(2, -1),
    b: Vec2Fix32.FromInt32(4, 1));

var ray = Ray2.FromOriginDirection(
    origin: Vec2Fix32.Zero,
    direction: Vec2Fix32.UnitX);

if (ray.TryIntersect(box, out var enter, out var exit))
{
    var point = ray.PointAt(enter);
    Console.WriteLine($"Entry: {point}; parameters: {enter} .. {exit}");
}
```

Rays also provide `TryIntersect` with another ray and `TryIntersectSegment` with a segment. Check the returned `bool` before using output parameters.

## Precision and ranges

Comparing squared distances avoids square roots. Use `Vec2Fix32.DistanceSquared` and `SqrLength64` when the result fits in `Fixed64`. For distance values, `Distance` uses an integer algorithm with a discrete result; `DistanceFast` uses `double`.

An `Unsafe` factory does not prevent subsequent arithmetic overflow. Choose coordinate scales and shape sizes within fixed-point ranges.

## Query internals

### Circle: early rejection without summing squares

`Circle.Contains(point)` computes coordinate differences in `long`, checks `|dx| ≤ r` and `|dy| ≤ r`, then compares `dx² ≤ r² − dy²`. This avoids a potentially overflowing sum of squares. Boundary contact counts as containment.

`Circle.Intersects(Circle)` similarly starts with axis rejection using the sum of radii. Subsequent calculations use wide unsigned values and `Int128` / `UInt128`: the radius sum can exceed `Fixed32` range.

### Ray–AABB: interval intersection

`AABB2.TryRayIntersect` starts with `[0, Fixed32.MaxValue]`. For each axis, it computes entry and exit parameters as `((boundary.Raw − origin.Raw) << 16) / direction.Raw`, orders them, and narrows the shared interval.

- For a zero direction component, the origin must lie within the corresponding slab.
- If the origin is inside the AABB, the entry parameter is zero.
- Success requires `tMin ≤ tMax`; contact is included.
- The interval is bounded by representable positive `Fixed32`, not infinity.

### Ray–segment: determinant

`Ray2.TryIntersectSegment` computes cross products in `Int128`. After normalizing the determinant sign, it checks the ray parameter's positivity and the segment parameter's [0, 1] range. Division and narrowing to `Fixed32` follow these checks.

A zero determinant returns `false`, including collinear overlap. An unrepresentable `Fixed32` parameter also returns `false`; this need not indicate the absence of a mathematical intersection.

### Tolerance without normalization

`Ray2.Contains` checks direction using a dot product and distance to the line using `cross² ≤ tolerance² * directionLength²`. No coordinate-difference normalization or square root is required. Points behind the origin are rejected regardless of tolerance.

Source: [AABB2](../../../modules/foundation/src/MBG.Core/Geometry/AABB2.cs), [Circle](../../../modules/foundation/src/MBG.Core/Geometry/Circle.cs), [Ray2](../../../modules/foundation/src/MBG.Core/Geometry/Ray2.cs), [Seg2](../../../modules/foundation/src/MBG.Core/Geometry/Seg2.cs).
