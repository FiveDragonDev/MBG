using System.Numerics;
using MBG.Core.Geometry;
using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using Xunit;

namespace MBG.Core.Tests.Geometry
{
    public sealed class GeometryTests
    {
        [Fact]
        public void BoxesAndSegmentsUseWideMidpoints()
        {
            var box = AABB2.FromCenterSize(Vec2Fix32.Zero, Vec2Fix32.FromInt32(4, 8));
            Assert.Equal(Vec2Fix32.FromInt32(2, 4), box.Max);

            var wide = AABB2.FromMinMax(Vec2Fix32.MinValue, Vec2Fix32.MaxValue);
            Assert.Equal(new Vec2Fix32(Fixed32.FromRaw(-1)), wide.Center);
            Assert.Equal(Vec2Fix32.MaxValue, wide.HalfSize);

            Assert.Equal(Vec2Fix32.MaxValue, Seg2.FromPoints(Vec2Fix32.MaxValue, Vec2Fix32.MaxValue).Center);
            Assert.False(AABB2.Empty.Intersects(Circle.Unit));

            Assert.Equal(box, box.Scale(Fixed32.MinusOne));
        }

        [Fact]
        public void ContainmentUsesConsistentScalesAndPreservesSmallDirections()
        {
            var ray = Ray2.FromPoints(Vec2Fix32.Zero, new Vec2Fix32(Fixed32.Epsilon32, Fixed32.Zero));
            Assert.Equal(Vec2Fix32.UnitX, ray.Direction);

            Assert.True(ray.Contains(Vec2Fix32.FromInt32(3, 1), Fixed32.One));
            Assert.False(ray.Contains(Vec2Fix32.FromInt32(3, 2), Fixed32.One));
            Assert.False(ray.Contains(Vec2Fix32.FromInt32(-1, 0), Fixed32.One));

            var segment = Seg2.FromPoints(Vec2Fix32.FromInt32(-1000, 0), Vec2Fix32.FromInt32(1000, 0));
            Assert.True(segment.Contains(Vec2Fix32.FromInt32(0, 1), Fixed32.One));
            Assert.False(segment.Contains(Vec2Fix32.FromInt32(0, 2), Fixed32.One));
            Assert.False(segment.Contains(Vec2Fix32.FromInt32(1001, 0), Fixed32.One));
        }

        [Fact]
        public void IntersectionsDoNotQuantizeReciprocals()
        {
            var ray = Ray2.FromOriginDirection(Vec2Fix32.Zero, Vec2Fix32.UnitX);
            var other = Ray2.FromOriginDirection(Vec2Fix32.FromInt32(10, -10), Vec2Fix32.UnitY);

            Assert.True(ray.TryIntersect(other, out var t, out var s));
            Assert.Equal((Fixed32)10, t);
            Assert.Equal((Fixed32)10, s);

            Assert.True(ray.TryIntersectSegment(Seg2.FromPoints(Vec2Fix32.FromInt32(10, -1000),
                Vec2Fix32.FromInt32(10, 1000)), out t, out s));
            Assert.Equal((Fixed32)10, t);
            Assert.Equal(Fixed32.Half, s);

            var box = AABB2.FromCorners(Vec2Fix32.FromInt32(5, -1), Vec2Fix32.FromInt32(10, 1));
            Assert.True(ray.TryIntersect(box, out t, out s));
            Assert.Equal((Fixed32)5, t);
            Assert.Equal((Fixed32)10, s);
        }

        [Fact]
        public void CirclePredicatesMatchBigIntegerAcrossFullCoordinateRange()
        {
            Random random = new(73);

            for (int i = 0; i < 10000; i++)
            {
                Vec2Fix32 a = RandomPoint(random), b = RandomPoint(random);
                int ar = random.Next(1, int.MaxValue), br = random.Next(1, int.MaxValue);
                var first = Circle.FromCenterRadius(a, Fixed32.FromRaw(ar));
                var second = Circle.FromCenterRadius(b, Fixed32.FromRaw(br));

                BigInteger dx = (long)a.X.Raw - b.X.Raw, dy = (long)a.Y.Raw - b.Y.Raw;
                BigInteger squared = dx * dx + dy * dy;
                BigInteger sum = (long)ar + br, difference = (long)ar - br;

                Assert.Equal(squared <= sum * sum, first.Intersects(second));
                Assert.Equal(squared <= (BigInteger)ar * ar, first.Contains(b));
                Assert.Equal(difference >= 0 && squared <= difference * difference, first.Contains(second));
            }
        }

        private static Vec2Fix32 RandomPoint(Random random) => new(
            Fixed32.FromRaw((int)random.NextInt64(int.MinValue, (long)int.MaxValue + 1)),
            Fixed32.FromRaw((int)random.NextInt64(int.MinValue, (long)int.MaxValue + 1)));

        [Fact]
        public void SegmentContainmentMatchesRationalOracle()
        {
            Random random = new(65);

            for (int i = 0; i < 10000; i++)
            {
                var a = RandomPoint(random); var b = RandomPoint(random); var point = RandomPoint(random);
                int tolerance = random.Next();

                BigInteger ax = (long)b.X.Raw - a.X.Raw, ay = (long)b.Y.Raw - a.Y.Raw;
                BigInteger px = (long)point.X.Raw - a.X.Raw, py = (long)point.Y.Raw - a.Y.Raw;
                BigInteger length = ax * ax + ay * ay, dot = px * ax + py * ay;
                BigInteger cross = px * ay - py * ax;

                bool expected = length == 0 ? px * px + py * py <= (BigInteger)tolerance * tolerance :
                    dot >= 0 && dot <= length && cross * cross <= (BigInteger)tolerance * tolerance * length;

                Assert.Equal(expected, Seg2.FromPoints(a, b).Contains(point, Fixed32.FromRaw(tolerance)));
            }
        }

        [Fact]
        public void NearlyParallelRaysAndLargeCirclesRemainValid()
        {
            var direction = new Vec2Fix32(Fixed32.One, Fixed32.Epsilon32);
            var ray = Ray2.FromOriginDirectionUnsafe(Vec2Fix32.Zero, direction);
            var other = Ray2.FromOriginDirectionUnsafe(new Vec2Fix32(Fixed32.Zero, Fixed32.FromRaw(1)), Vec2Fix32.UnitX);
            Assert.True(ray.TryIntersect(other, out var t, out var s));
            Assert.Equal(Fixed32.One, t);
            Assert.Equal(Fixed32.One, s);

            var circle = Circle.FromCenterRadius(Vec2Fix32.Zero, Fixed32.MaxValue);
            Assert.True(circle.Intersects(Circle.FromCenterRadius(Vec2Fix32.MaxValue, Fixed32.MaxValue)));

            Assert.False(AABB2.Empty.Intersects(AABB2.FromMinMax(Vec2Fix32.MinValue, Vec2Fix32.MaxValue)));
            Assert.False(AABB2.Unit.Contains(AABB2.Empty));

            Assert.False(circle.Contains(AABB2.Empty));
        }
    }
}
