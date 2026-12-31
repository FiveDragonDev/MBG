using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Normalized;
using MBG.Core.Mathematics.Vectors;
using System.Numerics;
using Xunit;

namespace MBG.Core.Tests.Mathematics
{
    public class FixedPointTests
    {
        [Theory]
        [InlineData(-32768d)]
        [InlineData(-1.25d)]
        [InlineData(0d)]
        [InlineData(1d)]
        [InlineData(32767.9999847412109375d)]
        public void ConversionsPreserveRepresentableValues(double value)
        {
            Assert.Equal(value, Fixed32.FromDouble(value).ToDouble());
            Assert.Equal(value, Fixed64.FromDouble(value).ToDouble());
        }

        [Fact]
        public void ConversionBoundariesAndParsing()
        {
            Assert.Equal(long.MinValue, Fixed64.FromDouble(-2147483648d).Raw);

            Assert.Equal(Fixed64.One, Fixed64.FromSingle(1));
            Assert.Equal(Fixed32.MinValue, Fixed32.FromSingle(-32768));

            Assert.Throws<OverflowException>(() => Fixed32.FromDouble(32768));
            Assert.Throws<OverflowException>(() => Fixed64.FromDouble(2147483648d));

            Assert.Throws<ArgumentOutOfRangeException>(() => Fixed32.FromDouble(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => Fixed64.FromSingle(float.PositiveInfinity));

            Assert.True(Fixed32.TryParse("1.25", System.Globalization.CultureInfo.InvariantCulture, out var parsed));

            Assert.Equal(1.25, parsed.ToDouble());

            Assert.False(Fixed64.TryParse("2147483648", System.Globalization.CultureInfo.InvariantCulture, out _));

            Assert.Equal(Fixed64.MaxValue, Fixed64.MaxValue * 1f);
            Assert.Equal(Fixed64.MaxValue, Fixed64.MaxValue / 1f);

            Assert.InRange(FixedMath.PI32.ToDouble(), 3.1415, 3.1416);
        }

        [Fact]
        public void ExactRootsMatchBigIntegerOracle()
        {
            Random random = new(42);
            long[] edges = [0, 1, 2, 65535, 65536, 4294967296, long.MaxValue];

            foreach (long raw in edges.Concat(Enumerable.Range(0, 10000).Select(_ => random.NextInt64(long.MaxValue))))
            {
                BigInteger n = (BigInteger)raw << 32;
                long expected = (long)IntegerSqrt(n);
                Assert.Equal(expected, FixedMath.Sqrt(Fixed64.FromRaw(raw)).Raw);
            }

            for (int i = 0; i < 10000; i++)
            {
                int raw = random.Next();
                Assert.Equal((int)IntegerSqrt((BigInteger)raw << 16), FixedMath.Sqrt(Fixed32.FromRaw(raw)).Raw);
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => FixedMath.Sqrt(Fixed64.MinusOne));
        }

        [Fact]
        public void NormalizedConversionsMatchExactRationalForEveryBitPattern()
        {
            for (int bits = 0; bits <= ushort.MaxValue; bits++)
            {
                var value = Norm16.FromBits((ushort)bits);
                Assert.Equal((int)((long)bits * Fixed32.OneRaw / 65535), value.ToFixed32().Raw);
                Assert.Equal(bits * Fixed64.OneRaw / 65535, value.ToFixed64().Raw);
            }
        }

        [Fact]
        public void MovementAndCheckedArithmeticHandleExtremeInputs()
        {
            Assert.Equal(int.MinValue + 65536, FixedMath.MoveTowards(Fixed32.MinValue, Fixed32.MaxValue, Fixed32.One).Raw);
            Assert.Equal(long.MinValue + Fixed64.OneRaw,
                FixedMath.MoveTowards(Fixed64.MinValue, Fixed64.MaxValue, Fixed64.One).Raw);

            Assert.Throws<OverflowException>(() => Vec2Fix32.AddChecked(Vec2Fix32.MaxValue, Vec2Fix32.One));
            Assert.Throws<OverflowException>(() => Vec2Fix32.SubtractChecked(Vec2Fix32.MinValue, Vec2Fix32.One));

            Assert.Equal(Vec2Fix32.Zero, Vec2Fix32.Lerp(Vec2Fix32.MinValue, Vec2Fix32.MaxValue, Fixed32.Half) +
                new Vec2Fix32(Fixed32.Epsilon32));
            Assert.Equal(new Vec2Fix32(Fixed32.One, Fixed32.Zero),
                Vec2Fix32.ClampMagnitude(Vec2Fix32.FromInt32(2, 0), Fixed32.One));

            Assert.Throws<OverflowException>(() => Vec2Fix32.DistanceSquared(Vec2Fix32.MinValue, Vec2Fix32.MaxValue));

            var distance = Vec2Fix32.Distance(Vec2Fix32.MinValue, Vec2Fix32.MaxValue);
            BigInteger delta = (BigInteger)uint.MaxValue;
            Assert.Equal((long)IntegerSqrt((delta * delta * 2) << 32), distance.Raw);
        }

        internal static BigInteger IntegerSqrt(BigInteger n)
        {
            if (n == 0) return 0;
            BigInteger low = 0, high = BigInteger.One << (int)((n.GetBitLength() + 1) / 2);

            while (low < high)
            {
                BigInteger mid = (low + high + 1) / 2;
                if (mid * mid <= n) low = mid; else high = mid - 1;
            }

            return low;
        }

        [Fact]
        public void RoundingBoundariesDoNotWrapAndFloorPreservesNegativeSemantics()
        {
            Assert.Equal(Fixed32.MaxValue, FixedMath.Round(Fixed32.MaxValue));
            Assert.Equal(Fixed64.MaxValue, FixedMath.Round(Fixed64.MaxValue));
            Assert.Equal(Fixed32.MaxValue, FixedMath.Ceiling(Fixed32.MaxValue));
            Assert.Equal(Fixed64.MaxValue, FixedMath.Ceiling(Fixed64.MaxValue));

            Assert.Throws<OverflowException>(() => FixedMath.Abs(Fixed32.MinValue));
            Assert.Throws<OverflowException>(() => FixedMath.Abs(Fixed64.MinValue));

            for (int raw = -200000; raw <= 200000; raw += 7)
            {
                var value = Fixed32.FromRaw(raw);

                Assert.Equal(Math.Floor(value.ToDouble()), FixedMath.Floor(value).ToDouble());
                Assert.Equal(Math.Ceiling(value.ToDouble()), FixedMath.Ceiling(value).ToDouble());
                Assert.Equal(Math.Round(value.ToDouble(), MidpointRounding.AwayFromZero), FixedMath.Round(value).ToDouble());
            }
        }

        [Fact]
        public void RootCorrectionHandlesAdjacentSquares()
        {
            for (long root = 1; root <= 46340; root += 17)
            {
                long squareRaw = root * root * Fixed64.OneRaw;
                foreach (long raw in new[] { squareRaw - 1, squareRaw, squareRaw + 1 })
                    Assert.Equal((long)IntegerSqrt((BigInteger)raw << 32), FixedMath.Sqrt(Fixed64.FromRaw(raw)).Raw);
            }
        }

        [Fact]
        public void PackedVectorRoundTripsPreserveAllBits()
        {
            Random random = new(19);

            for (int i = 0; i < 10000; i++)
            {
                ulong bits = (ulong)random.NextInt64() | ((ulong)(i & 1) << 63);
                Assert.Equal(bits, Vec2Fix32.Unpack(bits).Bits);
                Assert.Equal(bits, new Vec2Fix32(bits).Bits);
            }
        }
    }
}
