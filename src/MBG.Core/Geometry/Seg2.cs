using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using System.Runtime.CompilerServices;

namespace MBG.Core.Geometry
{
    public readonly struct Seg2 : IEquatable<Seg2>
    {
        #region Properties

        public Vec2Fix32 Direction
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => B - A;
        }

        public Vec2Fix32 Center
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Vec2Fix32.ShRRaw(A + B, 1);
        }

        public AABB2 Bounds
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => AABB2.FromCorners(A, B);
        }

        public Fixed64 LengthSq64
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Vec2Fix32.DistanceSquared(A, B);
        }

        #endregion

        public Vec2Fix32 A { get; }
        public Vec2Fix32 B { get; }

        #region Construction

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private Seg2(Vec2Fix32 a, Vec2Fix32 b)
        {
            A = a;
            B = b;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Seg2 FromPoints(Vec2Fix32 a, Vec2Fix32 b) => new(a, b);

        #endregion

        #region Evaluation

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vec2Fix32 PointAt(Fixed32 t) => A + (B - A) * t;

        #endregion

        #region Containment

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(Vec2Fix32 point, Fixed32 tolerance)
        {
            var ab = B - A;
            var ap = point - A;

            var d = Vec2Fix32.Dot(ab, ab);
            if (d.Raw == 0) return Vec2Fix32.DistanceSquared(A, point) <= Fixed64.FromRaw(tolerance.Raw * tolerance.Raw);

            var t = Vec2Fix32.Dot(ap, ab) * (Fixed32.One / d);
            if (t < Fixed32.Zero || t > Fixed32.One) return false;

            var closest = A + ab * t;
            return Vec2Fix32.DistanceSquared(closest, point) <= Fixed64.FromRaw(tolerance.Raw * tolerance.Raw);
        }

        #endregion

        #region Comparison

        public static bool operator ==(Seg2 a, Seg2 b) => a.A == b.A && a.B == b.B;
        public static bool operator !=(Seg2 a, Seg2 b) => !(a == b);
        
        public bool Equals(Seg2 other) => A == other.A && B == other.B;
        public override bool Equals(object? obj) => obj is Seg2 o && Equals(o);

        public override int GetHashCode() => HashCode.Combine(A, B);

        #endregion

        #region Parasing / Formatting

        public override string ToString() => $"Seg2({A} -> {B})";

        #endregion
    }
}
