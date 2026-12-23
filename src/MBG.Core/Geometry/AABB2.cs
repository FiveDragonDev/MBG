using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Core.Geometry
{
    /// <summary>An axis-aligned rectangle represented by its inclusive minimum and maximum corners.</summary>
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public readonly struct AABB2 : IEquatable<AABB2>
    {
        #region Constants

        public const int ByteSize = 2 * Vec2Fix32.ByteSize;

        #endregion

        #region Values

        public static readonly AABB2 Empty = new(Vec2Fix32.MaxValue, Vec2Fix32.MinValue);
        public static readonly AABB2 Unit = new(-Vec2Fix32.Half, Vec2Fix32.Half);

        #endregion

        #region Properties

        public Vec2Fix32 Center
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new(Fixed32.FromRaw((int)(((long)Min.X.Raw + Max.X.Raw) >> 1)),
                Fixed32.FromRaw((int)(((long)Min.Y.Raw + Max.Y.Raw) >> 1)));
        }

        public Vec2Fix32 HalfSize
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new(Fixed32.FromRaw((int)(((long)Max.X.Raw - Min.X.Raw) >> 1)),
                Fixed32.FromRaw((int)(((long)Max.Y.Raw - Min.Y.Raw) >> 1)));
        }
        public Vec2Fix32 Size
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Max - Min;
        }

        public Fixed32 Width
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Max.X - Min.X;
        }
        public Fixed32 Height
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Max.Y - Min.Y;
        }

        public Fixed32 Perimeter
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Fixed32.ShLRaw(Width + Height, 1);
        }

        public Fixed32 Area
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => IsEmpty ? Fixed32.Zero : Width * Height;
        }

        public Fixed64 Area64
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => IsEmpty ? Fixed64.Zero : Fixed64.FromRaw(checked(
                ((long)Max.X.Raw - Min.X.Raw) * ((long)Max.Y.Raw - Min.Y.Raw)));
        }

        public bool IsEmpty
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Min.X > Max.X || Min.Y > Max.Y;
        }

        #endregion

        public Vec2Fix32 Min { get; }
        public Vec2Fix32 Max { get; }

        #region Construction

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private AABB2(Vec2Fix32 min, Vec2Fix32 max)
        {
            Min = min;
            Max = max;
        }

        /// <summary>Creates a box without validating corner order.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AABB2 FromMinMaxUnsafe(Vec2Fix32 min, Vec2Fix32 max) => new(min, max);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AABB2 FromMinMax(Vec2Fix32 min, Vec2Fix32 max)
        {
            if (min.X > max.X || min.Y > max.Y) throw new InvalidOperationException();
            return new(min, max);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AABB2 FromCorners(Vec2Fix32 a, Vec2Fix32 b) =>
            new(FixedMath.Min(a, b), FixedMath.Max(a, b));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AABB2 FromCenterSize(Vec2Fix32 center, Vec2Fix32 size)
        {
            if (size.HasNegativeComponent) throw new ArgumentOutOfRangeException(nameof(size));
            var halfSize = Vec2Fix32.ShRRaw(size, 1);
            return new(center - halfSize, center + halfSize);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AABB2 FromCircle(Circle circle) => circle.Bounds;

        #endregion

        #region Conversion

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Deconstruct(out Vec2Fix32 min, out Vec2Fix32 max) => (min, max) = (Min, Max);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Deconstruct(out Vec2Fix32 min, out Vec2Fix32 max, out Vec2Fix32 center, out Vec2Fix32 size) =>
            (min, max, center, size) = (Min, Max, Center, Size);

        /// <summary>Writes the four corners clockwise, starting at <see cref="Min"/>.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void GetCorners(Span<Vec2Fix32> corners)
        {
            if (corners.Length < 4) throw new ArgumentException("Need at least 4 corners.", nameof(corners));
            corners[0] = Min;
            corners[1] = new(Max.X, Min.Y);
            corners[2] = Max;
            corners[3] = new(Min.X, Max.Y);
        }

        #endregion

        #region Containment

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(Vec2Fix32 point) =>
            point.X >= Min.X && point.X <= Max.X &&
            point.Y >= Min.Y && point.Y <= Max.Y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(in AABB2 other) =>
            !other.IsEmpty && other.Min.X >= Min.X && other.Max.X <= Max.X &&
            other.Min.Y >= Min.Y && other.Max.Y <= Max.Y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(Circle other) => !IsEmpty &&
            (long)other.Center.X.Raw - other.Radius.Raw >= Min.X.Raw &&
            (long)other.Center.X.Raw + other.Radius.Raw <= Max.X.Raw &&
            (long)other.Center.Y.Raw - other.Radius.Raw >= Min.Y.Raw &&
            (long)other.Center.Y.Raw + other.Radius.Raw <= Max.Y.Raw;

        #endregion

        #region Intersection

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Intersects(in AABB2 other) =>
            !IsEmpty && !other.IsEmpty && Min.X <= other.Max.X && Max.X >= other.Min.X &&
            Min.Y <= other.Max.Y && Max.Y >= other.Min.Y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Intersects(in Circle circle)
        {
            if (IsEmpty) return false;
            long r = circle.Radius.Raw;

            long dx = 0;
            if (circle.Center.X.Raw < Min.X.Raw) dx = (long)Min.X.Raw - circle.Center.X.Raw;
            else if (circle.Center.X.Raw > Max.X.Raw) dx = (long)circle.Center.X.Raw - Max.X.Raw;
            if (dx > r) return false;

            long dy = 0;
            if (circle.Center.Y.Raw < Min.Y.Raw) dy = (long)Min.Y.Raw - circle.Center.Y.Raw;
            else if (circle.Center.Y.Raw > Max.Y.Raw) dy = (long)circle.Center.Y.Raw - Max.Y.Raw;
            if (dy > r) return false;

            long r2 = circle.SqrRadius64.Raw;
            return dx * dx <= r2 - dy * dy;
        }

        /// <summary>Returns the overlap, or <see langword="null"/> when the boxes do not intersect.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public AABB2? Intersection(in AABB2 other)
        {
            if (!Intersects(other)) return null;
            return new(FixedMath.Max(Min, other.Min), FixedMath.Min(Max, other.Max));
        }

        public bool TryGetIntersection(in AABB2 other, [MaybeNullWhen(false)] out AABB2 intersection)
        {
            if (!Intersects(in other))
            {
                intersection = default;
                return false;
            }

            intersection = new(FixedMath.Max(Min, other.Min), FixedMath.Min(Max, other.Max));
            return true;
        }

        public bool TryRayIntersect(in Ray2 ray, out Fixed32 enter, out Fixed32 exit)
        {
            enter = Fixed32.Zero;
            exit = Fixed32.MaxValue;

            if (IsEmpty) return false;

            if (!ClipSlab(ray.Origin.X, ray.Direction.X, Min.X, Max.X, ref enter, ref exit)) return false;
            if (!ClipSlab(ray.Origin.Y, ray.Direction.Y, Min.Y, Max.Y, ref enter, ref exit)) return false;

            return enter <= exit;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            static bool ClipSlab(Fixed32 origin, Fixed32 direction,
                Fixed32 min, Fixed32 max, ref Fixed32 tMin, ref Fixed32 tMax)
            {
                if (direction.Raw == 0)
                    return origin >= min && origin <= max;

                long t1 = (((long)min.Raw - origin.Raw) << 16) / direction.Raw;
                long t2 = (((long)max.Raw - origin.Raw) << 16) / direction.Raw;
                if (t1 > t2) (t1, t2) = (t2, t1);

                if (t1 > tMax.Raw || t2 < tMin.Raw) return false;
                if (t1 > tMin.Raw) tMin = Fixed32.FromRaw((int)t1);
                if (t2 < tMax.Raw) tMax = Fixed32.FromRaw((int)t2);

                return tMin <= tMax;
            }
        }

        #endregion

        #region Transform

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public AABB2 Expand(Vec2Fix32 point) => new(FixedMath.Min(Min, point), FixedMath.Max(Max, point));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public AABB2 Expand(Fixed32 margin)
        {
            Vec2Fix32 v = new(margin);
            return new(Min - v, Max + v);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public AABB2 Shrink(Fixed32 margin) => Expand(-margin);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public AABB2 Translate(Vec2Fix32 offset) => FromMinMaxUnsafe(Min + offset, Max + offset);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public AABB2 Scale(Vec2Fix32 factor) => IsEmpty ? Empty : FromCorners(
            new(Min.X * factor.X, Min.Y * factor.Y),
            new(Max.X * factor.X, Max.Y * factor.Y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public AABB2 Scale(Fixed32 factor) => IsEmpty ? Empty : FromCorners(
            new(Min.X * factor, Min.Y * factor),
            new(Max.X * factor, Max.Y * factor));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public AABB2 Union(in AABB2 other) => new(FixedMath.Min(Min, other.Min), FixedMath.Max(Max, other.Max));

        #endregion

        #region Other

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vec2Fix32 Clamp(Vec2Fix32 point) => new(
            point.X < Min.X ? Min.X : point.X > Max.X ? Max.X : point.X,
            point.Y < Min.Y ? Min.Y : point.Y > Max.Y ? Max.Y : point.Y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Fixed64 SqrDistance64(Vec2Fix32 point)
        {
            long dx = point.X.Raw < Min.X.Raw ? (long)Min.X.Raw - point.X.Raw :
                point.X.Raw > Max.X.Raw ? (long)point.X.Raw - Max.X.Raw : 0;
            long dy = point.Y.Raw < Min.Y.Raw ? (long)Min.Y.Raw - point.Y.Raw :
                point.Y.Raw > Max.Y.Raw ? (long)point.Y.Raw - Max.Y.Raw : 0;
            return Fixed64.FromRaw(checked(dx * dx + dy * dy));
        }

        #endregion

        #region Comparison

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(AABB2 a, AABB2 b) => a.Equals(b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(AABB2 a, AABB2 b) => !a.Equals(b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(AABB2 other) => Min == other.Min && Max == other.Max;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object? obj) => obj is AABB2 other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => HashCode.Combine(Min, Max);

        #endregion

        #region Parsing / Formatting

        public override string ToString() => $"[{Min} .. {Max}]";

        #endregion
    }
}
