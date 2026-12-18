using MBG.Core.Mathematics.Angles;
using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using System.Runtime.CompilerServices;

namespace MBG.Core.Geometry
{
    public readonly struct Ray2 : IEquatable<Ray2>
    {
        #region Properties

        public Angle32 Angle
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Angle32.FromRadians(Math.Atan2((double)Direction.Y, (double)Direction.X));
        }

        #endregion

        public Vec2Fix32 Origin { get; }
        public Vec2Fix32 Direction { get; }

        #region Construction

        private Ray2(Vec2Fix32 origin, Vec2Fix32 direction)
        {
            Origin = origin;
            Direction = direction;
        }

        // Direction == Zero || Direction.Length != 1 => UB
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
            var dir = to - from;
            if (dir.SqrLength == 0) throw new ArgumentException("Ray direction must be non-zero.");
            return new(from, dir.Normalized());
        }

        #endregion

        #region Evaluation

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vec2Fix32 PointAt(Fixed32 t) => Origin + Direction * t;

        #endregion

        #region Intersection

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryIntersect(in AABB2 box, out Fixed32 t, out Fixed32 tMax) =>
            box.TryRayIntersect(in this, out t, out tMax);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryIntersect(in Ray2 other, out Fixed32 t1, out Fixed32 t2)
        {
            t1 = t2 = default;

            var det = Vec2Fix32.Cross(Direction, other.Direction);
            if (det.Raw == 0) return false;

            var diff = other.Origin - Origin;
            t1 = Vec2Fix32.Cross(diff, other.Direction) * (Fixed32.One / det);
            t2 = Vec2Fix32.Cross(diff, Direction) * (Fixed32.One / det);

            return t1 >= Fixed32.Zero && t2 >= Fixed32.Zero;
        }

        public bool TryIntersectSegment(in Seg2 segment, out Fixed32 t, out Fixed32 s)
        {
            t = s = default;
            
            var segDir = segment.B - segment.A;
            var det = Vec2Fix32.Cross(Direction, segDir);
            if (det.Raw == 0) return false;

            var diff = segment.A - Origin;
            var inv = Fixed32.One / det;
            
            t = Vec2Fix32.Cross(diff, segDir) * inv;
            s = Vec2Fix32.Cross(diff, Direction) * inv;

            return t >= Fixed32.Zero && s >= Fixed32.Zero && s <= Fixed32.One;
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
            var rel = point - Origin;
            if (Vec2Fix32.Dot(rel, Direction) < Fixed32.Zero) return false;

            long c = FixedMath.Abs(Vec2Fix32.Cross(rel, Direction)).Raw;
            long t = tolerance.Raw;
            long dLen2 = ((long)Direction.X.Raw * Direction.X.Raw) + ((long)Direction.Y.Raw * Direction.Y.Raw);

            return c * c <= t * t * dLen2;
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
