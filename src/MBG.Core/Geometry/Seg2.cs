using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using System.Runtime.CompilerServices;

namespace MBG.Core.Geometry
{
    /// <summary>A line segment defined by two endpoints.</summary>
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
            get => new(Fixed32.FromRaw((int)(((long)A.X.Raw + B.X.Raw) >> 1)),
                Fixed32.FromRaw((int)(((long)A.Y.Raw + B.Y.Raw) >> 1)));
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
        public Vec2Fix32 PointAt(Fixed32 t) => Vec2Fix32.Lerp(A, B, t);

        #endregion

        #region Containment

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(Vec2Fix32 point, Fixed32 tolerance)
        {
            if (tolerance.Raw < 0) throw new ArgumentOutOfRangeException(nameof(tolerance));
            long ax = (long)B.X.Raw - A.X.Raw, ay = (long)B.Y.Raw - A.Y.Raw;
            long px = (long)point.X.Raw - A.X.Raw, py = (long)point.Y.Raw - A.Y.Raw;
            UInt128 lengthSquared = GeometryMath.SquareSumRaw(ax, ay);
            ulong toleranceSquared = (ulong)((long)tolerance.Raw * tolerance.Raw);
            if (lengthSquared == 0) return GeometryMath.SquareSumRaw(px, py) <= toleranceSquared;
            Int128 projection = (Int128)px * ax + (Int128)py * ay;
            if (projection < 0 || (UInt128)projection > lengthSquared) return false;
            UInt128 cross = (UInt128)Int128.Abs(GeometryMath.CrossRaw(px, py, ax, ay));
            if (cross > ulong.MaxValue) return false;
            return cross * cross <= toleranceSquared * lengthSquared;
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
