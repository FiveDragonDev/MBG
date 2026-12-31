using MBG.Core.Geometry;
using MBG.Core.Mathematics.Angles;
using MBG.Core.Mathematics.Batch;
using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Normalized;
using MBG.Core.Mathematics.Vectors;
using System.Numerics;
using System.Runtime.InteropServices;
using Xunit;

namespace MBG.Core.Tests.Mathematics
{
    public class VectorPipelineTests
    {
        [Fact]
        public void NormalizedInterpolationMatchesRationalAtRangeBoundaries()
        {
            foreach (ushort bits in new ushort[] { 0, 1, 32767, 32768, 65534, 65535 })
            {
                var weight = Norm16.FromBits(bits);
                long expected = (long)(((BigInteger)long.MinValue * (65535 - bits) + (BigInteger)long.MaxValue * bits) / 65535);
                Assert.Equal(expected, FixedMath.Lerp(Fixed64.MinValue, Fixed64.MaxValue, weight).Raw);
                int expected32 = (int)(((BigInteger)int.MinValue * (65535 - bits) + (BigInteger)int.MaxValue * bits) / 65535);
                Assert.Equal(new Vec2Fix32(Fixed32.FromRaw(expected32)), Vec2Fix32.Lerp(Vec2Fix32.MinValue, Vec2Fix32.MaxValue, weight));
            }
            Assert.Equal(Norm16.One, Norm16.FromRatio(long.MaxValue, long.MaxValue));
            Assert.Equal(Norm16.Half, Norm16.FromRatio(1, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => Norm16.FromRatio(1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => Norm16.FromRatio(-1, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => Norm16.FromRatio(3, 2));
        }

        [Fact]
        public void AngularMovementCrossesSeamAndResolvesHalfTurnTie()
        {
            var from = Angle32.FromDegrees(350d);
            var to = Angle32.FromDegrees(10d);
            Assert.Equal(from, Angle32.Lerp(from, to, Norm16.Zero));
            Assert.Equal(to, Angle32.Lerp(from, to, Norm16.One));
            Assert.True(Angle32.AbsDifference(Angle32.Zero, Angle32.Lerp(from, to, Norm16.Half)).ToDegrees() < 0.001);
            Assert.Equal(Angle32.ThreeQuarterTurn, Angle32.MoveTowards(Angle32.Zero, Angle32.HalfTurn, Angle32.QuarterTurn));
            Assert.Equal(to, Angle32.MoveTowards(from, to, Angle32.QuarterTurn));
            Assert.Equal(from, Angle32.MoveTowards(from, to, Angle32.Zero));
            Assert.Throws<ArgumentOutOfRangeException>(() => Angle32.MoveTowards(from, to, Angle32.ThreeQuarterTurn));
        }

        [Fact]
        public void VectorOperationsHandleWideProductsAndCardinalRotations()
        {
            var value = Vec2Fix32.FromInt32(300, -400);
            Assert.Equal(Fixed64.FromInt32(250000), Vec2Fix32.Dot64(value, value));
            Assert.Equal(Fixed64.Zero, Vec2Fix32.Cross64(value, value));
            Assert.Throws<OverflowException>(() => Vec2Fix32.Dot64(Vec2Fix32.MinValue, Vec2Fix32.MinValue));
            Assert.Equal(Vec2Fix32.FromInt32(400, 300), Vec2Fix32.Rotate(value, Angle32.QuarterTurn));
            Assert.Equal(value, Vec2Fix32.Rotate(value, Angle32.Zero));
            Assert.Equal(Vec2Fix32.UnitY, Ray2.FromOriginAngle(Vec2Fix32.Zero, Angle32.QuarterTurn).Direction);
            Assert.Equal(Angle32.QuarterTurn, Vec2Fix32.UnitY.Angle);
            Assert.Throws<OverflowException>(() => Vec2Fix32.Rotate(Vec2Fix32.MinValue, Angle32.HalfTurn));
            Assert.Throws<OverflowException>(() => checked(Vec2Fix32.MaxValue + Vec2Fix32.One));
            Assert.Throws<OverflowException>(() => checked(Vec2Fix32.MaxValue * 2));
            Assert.Throws<OverflowException>(() => checked(Vec2Fix32.MaxValue / Fixed32.Half));
            Assert.Equal(value.X, value[0]);
            Assert.Throws<ArgumentOutOfRangeException>(() => value[2]);
        }

        [Fact]
        public void BatchMatchesScalarAcrossSimdBoundariesAndInPlace()
        {
            Assert.Equal(Vec2Fix32.ByteSize, Marshal.SizeOf<Vec2Fix32>());
            Random random = new(1729);
            foreach (int count in new[] { 0, 1, Vector<int>.Count - 1, Vector<int>.Count, Vector<int>.Count + 1, 257 })
            {
                var left = Enumerable.Range(0, count).Select(_ => new Vec2Fix32(Fixed32.FromRaw((int)random.NextInt64(int.MinValue, (long)int.MaxValue + 1)), Fixed32.MinValue)).ToArray();
                var right = Enumerable.Range(0, count).Select(_ => new Vec2Fix32(Fixed32.MaxValue, Fixed32.FromRaw(random.Next()))).ToArray();
                var result = Enumerable.Repeat(Vec2Fix32.One, count + 1).ToArray();
                Vec2Fix32Batch.Add(left, right, result);
                Assert.Equal(left.Zip(right, (a, b) => a + b), result.Take(count));
                Assert.Equal(Vec2Fix32.One, result[count]);
                Vec2Fix32Batch.Subtract(left, right, result);
                Assert.Equal(left.Zip(right, (a, b) => a - b), result.Take(count));
                var expected = left.Zip(right, (a, b) => a + b).ToArray();
                Vec2Fix32Batch.Add(left, right, left);
                Assert.Equal(expected, left);
                expected = left.Select(v => v * Fixed32.Half).ToArray();
                Vec2Fix32Batch.Scale(left, Fixed32.Half, left);
                Assert.Equal(expected, left);
                expected = left.Zip(right, (a, b) => a + b * Fixed32.Half).ToArray();
                Vec2Fix32Batch.AddScaled(left, right, Fixed32.Half, left);
                Assert.Equal(expected, left);
                Vec2Fix32Batch.Lerp(left, right, Norm16.One, left);
                Assert.Equal(right, left);
            }
        }

        [Fact]
        public void BatchRejectsInvalidBuffersBeforeWriting()
        {
            var values = Enumerable.Repeat(Vec2Fix32.One, 10).ToArray();
            var original = values.ToArray();
            Assert.Throws<ArgumentException>(() => Vec2Fix32Batch.Add(values.AsSpan(0, 8), values.AsSpan(0, 8), values.AsSpan(1, 8)));
            Assert.Throws<ArgumentException>(() => Vec2Fix32Batch.Subtract(values.AsSpan(1, 8), values.AsSpan(1, 8), values.AsSpan(0, 8)));
            Assert.Throws<ArgumentException>(() => Vec2Fix32Batch.Add(values, values.AsSpan(0, 9), values));
            Assert.Throws<ArgumentException>(() => Vec2Fix32Batch.Scale(values, Fixed32.One, values.AsSpan(0, 9)));
            Assert.Equal(original, values);
        }
    }
}
