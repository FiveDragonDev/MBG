using MBG.Core.Mathematics.Angles;
using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using System.Runtime.CompilerServices;

namespace MBG.Core.Geometry
{
    /// <summary>A ray with a normalized direction.</summary>
    public readonly struct Ray2 : IEquatable<Ray2>
    {
        #region Properties

        public Angle32 Angle
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Direction.Angle;
        }

        #endregion

        public Vec2Fix32 Origin { get; }
        public Vec2Fix32 Direction { get; }

        #region Construction

        public static Ray2 FromOriginAngle(Vec2Fix32 origin, Angle32 angle) => new(origin, Vec2Fix32.FromAngle(angle));

        private Ray2(Vec2Fix32 origin, Vec2Fix32 direction)
        {
            Origin = origin;
            Direction = direction;
        }

        /// <summary>Creates a ray without validating or normalizing its direction.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Ray2 FromOriginDirectionUnsafe(Vec2Fix32 origin, Vec2Fix32 direction) => new(origin, direction);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Ray2 FromOriginDirection(Vec2Fix32 origin, Vec2Fix32 direction)
        {
            if (direction.IsZero) throw new ArgumentException("Ray direction must be non-zero.", nameof(direction));
            return new(origin, direction.Normalized());
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Ray2 FromPoints(Vec2Fix32 from, Vec2Fix32 to)
        {
            long x = (long)to.X.Raw - from.X.Raw, y = (long)to.Y.Raw - from.Y.Raw;
            if ((x | y) == 0) throw new ArgumentException("Ray direction must be non-zero.");
            double inverseLength = 1 / Math.Sqrt((double)x * x + (double)y * y);
            return new(from, Vec2Fix32.FromDouble(x * inverseLength, y * inverseLength));
        }

        #endregion

        #region Evaluation

        /// <summary>Returns the point at distance <paramref name="t"/> from the origin.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vec2Fix32 PointAt(Fixed32 t) => Origin + Direction * t;

        #endregion

        #region Intersection

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryIntersect(in AABB2 box, out Fixed32 enter, out Fixed32 exit) =>
            box.TryRayIntersect(in this, out enter, out exit);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryIntersect(in Ray2 other, out Fixed32 rayPoint1, out Fixed32 rayPoint2) =>
            IntersectParameters(other.Origin, other.Direction.X.Raw,
                other.Direction.Y.Raw, false, out rayPoint1, out rayPoint2);

        public bool TryIntersectSegment(in Seg2 segment, out Fixed32 rayPoint, out Fixed32 segmentPoint) =>
            IntersectParameters(segment.A, (long)segment.B.X.Raw - segment.A.X.Raw,
                (long)segment.B.Y.Raw - segment.A.Y.Raw, true, out rayPoint, out segmentPoint);

        private bool IntersectParameters(Vec2Fix32 origin, long x, long y, bool segment,
            out Fixed32 t, out Fixed32 s)
        {
            t = s = default;
            Int128 determinant = GeometryMath.CrossRaw(Direction.X.Raw, Direction.Y.Raw, x, y);
            if (determinant == 0) return false;
            long dx = (long)origin.X.Raw - Origin.X.Raw, dy = (long)origin.Y.Raw - Origin.Y.Raw;
            Int128 tn = GeometryMath.CrossRaw(dx, dy, x, y);
            Int128 sn = GeometryMath.CrossRaw(dx, dy, Direction.X.Raw, Direction.Y.Raw);
            if (determinant < 0) { determinant = -determinant; tn = -tn; sn = -sn; }
            if (tn < 0 || sn < 0 || (segment && sn > determinant)) return false;
            Int128 tr = (tn << 16) / determinant, sr = (sn << 16) / determinant;
            if (tr > int.MaxValue || sr > int.MaxValue) return false;
            t = Fixed32.FromRaw((int)tr);
            s = Fixed32.FromRaw((int)sr);
            return true;
        }

        #endregion

        #region Reflection

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Ray2 Reflect(Vec2Fix32 normal)
        {
            var d = Direction - normal * Fixed32.ShLRaw(Vec2Fix32.Dot(Direction, normal), 1);
            return FromOriginDirectionUnsafe(Origin, d);
        }

        #endregion

        #region Containment

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(Vec2Fix32 point, Fixed32 tolerance)
        {
            if (tolerance.Raw < 0) throw new ArgumentOutOfRangeException(nameof(tolerance));
            long x = (long)point.X.Raw - Origin.X.Raw, y = (long)point.Y.Raw - Origin.Y.Raw;
            long dx = Direction.X.Raw, dy = Direction.Y.Raw;
            if ((dx | dy) == 0) return false;
            if ((Int128)x * dx + (Int128)y * dy < 0) return false;
            UInt128 cross = (UInt128)Int128.Abs(GeometryMath.CrossRaw(x, y, dx, dy));
            if (cross > ulong.MaxValue) return false;
            return cross * cross <= (UInt128)((long)tolerance.Raw * tolerance.Raw) * GeometryMath.SquareSumRaw(dx, dy);
        }

        #endregion

        #region Comparison

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(Ray2 a, Ray2 b) => a.Equals(b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(Ray2 a, Ray2 b) => !a.Equals(b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Ray2 other) => Origin == other.Origin && Direction == other.Direction;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object? obj) => obj is Ray2 other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => HashCode.Combine(Origin, Direction);

        #endregion

        #region Parsing / Formatting

        public override string ToString() => $"Ray2(Origin={Origin}, Direction={Direction})";

        #endregion
    }
}
