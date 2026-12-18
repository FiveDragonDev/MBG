using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using System.Runtime.CompilerServices;

namespace MBG.Core.Geometry
{
    public readonly struct Circle : IEquatable<Circle>
    {
        #region Values

        public static readonly Circle Unit = new(Vec2Fix32.Zero, Fixed32.Half);

        #endregion

        #region Properties

        public AABB2 Bounds
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                Vec2Fix32 halfSize = new(Radius);
                return AABB2.FromMinMaxUnsafe(Center - halfSize, Center + halfSize);
            }
        }

        public Fixed32 SqrRadius
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Fixed32.MultiplyChecked(Radius, Radius);
        }
        public Fixed64 SqrRadius64
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Fixed64.FromRaw((long)Radius.Raw * Radius.Raw);
        }

        public Fixed32 Area
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Fixed32.MultiplyChecked(SqrRadius, FixedMath.PI32);
        }
        public Fixed64 Area64
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Fixed64.MultiplyChecked(SqrRadius64, FixedMath.PI64);
        }

        public Fixed32 Circumference
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => FixedMath.Tau32 * Radius;
        }

        #endregion

        public Vec2Fix32 Center { get; }
        public Fixed32 Radius { get; }

        #region Construction

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private Circle(Vec2Fix32 center, Fixed32 radius)
        {
            Center = center;
            Radius = radius;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Circle FromCenterRadiusUnsafe(Vec2Fix32 center, Fixed32 radius) => new(center, radius);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Circle FromCenterRadius(Vec2Fix32 center, Fixed32 radius)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(radius, Fixed32.Zero);
            return new(center, radius);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Circle FromCenterPoint(Vec2Fix32 center, Vec2Fix32 point)
        {
            var sqr = Vec2Fix32.DistanceSquared(center, point);
            var r = FixedMath.Sqrt64Fast(sqr);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(r, Fixed64.Zero);
            return new(center, (Fixed32)r);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Circle FromDiameter(Vec2Fix32 center, Fixed32 diameter) =>
            new(center, Fixed32.ShRRaw(diameter, 1));

        #endregion

        #region Containment

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(Vec2Fix32 point) => Vec2Fix32.DistanceSquared(Center, point) <= SqrRadius64;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(Circle other)
        {
            long dr = (long)Radius.Raw - other.Radius.Raw;
            if (dr < 0) return false;
            return Vec2Fix32.DistanceSquared(Center, other.Center) <= Fixed64.FromRaw(dr * dr);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(in AABB2 box)
        {
            long dxMin = (long)Center.X.Raw - box.Min.X.Raw;
            long dxMax = (long)Center.X.Raw - box.Max.X.Raw;
            long dyMin = (long)Center.Y.Raw - box.Min.Y.Raw;
            long dyMax = (long)Center.Y.Raw - box.Max.Y.Raw;

            long dx = Math.Max(Math.Abs(dxMin), Math.Abs(dxMax));
            long dy = Math.Max(Math.Abs(dyMin), Math.Abs(dyMax));

            long r = Radius.Raw;
            if (dx > r || dy > r) return false;
            return dx * dx + dy * dy <= r * r;
        }

        #endregion

        #region Intersection

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Intersects(Circle other)
        {
            long r = (long)Radius.Raw + other.Radius.Raw;

            long dx = (long)Center.X.Raw - other.Center.X.Raw;
            if (dx > r || dx < -r) return false;

            long dy = (long)Center.Y.Raw - other.Center.Y.Raw;
            if (dy > r || dy < -r) return false;

            return dx * dx + dy * dy <= r * r;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Intersects(in AABB2 box) => box.Intersects(this);

        #endregion

        #region Transform

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Circle Translate(Vec2Fix32 offset) => new(Center + offset, Radius);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Circle Scale(Fixed32 factor) => new(new(Center.X * factor, Center.Y * factor), Radius * factor);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Circle Expand(Fixed32 margin) => new(Center, Radius + margin);

        #endregion

        #region Comparison

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(Circle a, Circle b) => a.Equals(b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(Circle a, Circle b) => !a.Equals(b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Circle other) => Center == other.Center && Radius == other.Radius;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object? obj) => obj is Circle other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => HashCode.Combine(Center, Radius);

        #endregion

        #region Parsing / Formatting

        public override string ToString() => $"Circle(Center={Center}, Radius={Radius})";

        #endregion
    }
}
