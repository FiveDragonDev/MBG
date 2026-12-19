using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using System.Runtime.CompilerServices;

namespace MBG.Core.Geometry
{
    /// <summary>A circle with a fixed-point center and positive radius.</summary>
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
            get => Fixed64.MultiplyCast(Radius, Radius);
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

        /// <summary>Creates a circle without validating that the radius is positive.</summary>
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
            var r = Vec2Fix32.Distance(center, point);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(r, Fixed64.Zero);
            return new(center, Fixed32.FromRaw(checked((int)(r.Raw >> 16))));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Circle FromDiameter(Vec2Fix32 center, Fixed32 diameter) =>
            FromCenterRadius(center, Fixed32.ShRRaw(diameter, 1));

        #endregion

        #region Containment

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(Vec2Fix32 point)
        {
            long r = Radius.Raw;
            long dx = (long)Center.X.Raw - point.X.Raw;
            if (dx > r || dx < -r) return false;
            long dy = (long)Center.Y.Raw - point.Y.Raw;
            if (dy > r || dy < -r) return false;
            return dx * dx <= r * r - dy * dy;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(Circle other)
        {
            long dr = (long)Radius.Raw - other.Radius.Raw;
            if (dr < 0) return false;
            return GeometryMath.DistanceSquaredRaw(Center, other.Center) <= (ulong)(dr * dr);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(in AABB2 box)
        {
            if (box.IsEmpty) return false;
            long dxMin = (long)Center.X.Raw - box.Min.X.Raw;
            long dxMax = (long)Center.X.Raw - box.Max.X.Raw;
            long dyMin = (long)Center.Y.Raw - box.Min.Y.Raw;
            long dyMax = (long)Center.Y.Raw - box.Max.Y.Raw;

            long dx = Math.Max(Math.Abs(dxMin), Math.Abs(dxMax));
            long dy = Math.Max(Math.Abs(dyMin), Math.Abs(dyMax));

            long r = Radius.Raw;
            if (dx > r || dy > r) return false;
            return dx * dx <= r * r - dy * dy;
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

            // Each square fits UInt64 after the axial rejection, but their sum may not.
            ulong r2 = (ulong)r * (ulong)r;
            ulong dy2 = (ulong)(dy * (Int128)dy);
            return (UInt128)((Int128)dx * dx) <= r2 - dy2;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Intersects(in AABB2 box) => box.Intersects(this);

        #endregion

        #region Transform

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Circle Translate(Vec2Fix32 offset) => new(Center + offset, Radius);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Circle Scale(Fixed32 factor)
        {
            Fixed32 magnitude = factor.Raw < 0 ? Fixed32.SubtractChecked(Fixed32.Zero, factor) : factor;
            return FromCenterRadius(Center * factor, Fixed32.MultiplyChecked(Radius, magnitude));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Circle Expand(Fixed32 margin) => FromCenterRadius(Center, Fixed32.AddChecked(Radius, margin));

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
