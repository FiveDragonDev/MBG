using MBG.Core.DataTypes.Fixed;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace MBG.Core.DataTypes.Geometry
{
    public readonly struct AABB2 : IEquatable<AABB2>
    {
        #region Values

        public static readonly AABB2 Empty = new(Vector2F64.MaxValue, Vector2F64.MinValue);
        public static readonly AABB2 One = new(-Vector2F64.Half, Vector2F64.Half);

        #endregion

        #region Properties

        public Vector2F64 Center
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (Min + Max) * 0.5f;
        }
        public Vector2F64 HalfSize
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (Max - Min) * 0.5f;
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

        public Fixed32 Area
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Width * Height;
        }

        public Fixed64 Area64
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (Fixed64)Width * (Fixed64)Height;
        }

        public bool IsEmpty
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Min.X > Max.X || Min.Y > Max.Y;
        }

        #endregion

        public Vector2F64 Min { get; }
        public Vector2F64 Max { get; }

        #region Construction

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private AABB2(Vector2F64 min, Vector2F64 max)
        {
            Min = min;
            Max = max;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AABB2 FromMinMaxUnsafe(Vector2F64 min, Vector2F64 max) => new(min, max);

        public static AABB2 FromMinMax(Vector2F64 min, Vector2F64 max)
        {
            if (min.X > max.X || min.Y > max.Y) throw new InvalidOperationException();
            return new(min, max);
        }

        public static AABB2 FromCorners(Vector2F64 a, Vector2F64 b) => new(FixedMath.Min(a, b), FixedMath.Max(a, b));

        public static AABB2 FromCenterSize(Vector2F64 center, Vector2F64 size)
        {
            var halfSize = size * 0.5f;
            return new(center - halfSize, center + halfSize);
        }

        #endregion

        #region Conversion

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Deconstruct(out Vector2F64 min, out Vector2F64 max) => (min, max) = (Min, Max);

        #endregion

        #region Math

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(Vector2F64 point) =>
            point.X >= Min.X && point.X <= Max.X &&
            point.Y >= Min.Y && point.Y <= Max.Y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(in AABB2 other) =>
            other.Min.X >= Min.X && other.Max.X <= Max.X &&
            other.Min.Y >= Min.Y && other.Max.Y <= Max.Y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Intersects(in AABB2 other) =>
            Min.X <= other.Max.X && Max.X >= other.Min.X &&
            Min.Y <= other.Max.Y && Max.Y >= other.Min.Y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public AABB2? Intersection(in AABB2 other)
        {
            if (!Intersects(other)) return null;
            return new(FixedMath.Max(Min, other.Min), FixedMath.Min(Max, other.Max));
        }

        public bool TryGetIntersection(in AABB2 other, [MaybeNullWhen(false)] out AABB2 intersection)
        {
            if (!Intersects(other))
            {
                intersection = default;
                return false;
            }

            intersection = new(FixedMath.Max(Min, other.Min), FixedMath.Min(Max, other.Max));
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public AABB2 Expand(Vector2F64 point) => new(FixedMath.Min(Min, point), FixedMath.Max(Max, point));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public AABB2 Expand(Fixed32 margin)
        {
            Vector2F64 v = new(margin);
            return new(Min - v, Max + v);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public AABB2 Union(in AABB2 other) => new(FixedMath.Min(Min, other.Min), FixedMath.Max(Max, other.Max));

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
