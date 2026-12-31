using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using System.Globalization;
using Xunit;

namespace MBG.Core.Tests.Mathematics
{
    public class NumericInteropTests
    {
        [Fact]
        public void MixedArithmeticPromotesToFixed64InBothOrders()
        {
            Fixed32 small = Fixed32.FromDouble(1.5);
            Fixed64 large = Fixed64.FromDouble(2.25);
            Fixed64 widened = small;
            Assert.Equal(1.5m, widened.ToDecimal());
            Assert.Equal(3.75m, (small + large).ToDecimal());
            Assert.Equal(3.75m, (large + small).ToDecimal());
            Assert.Equal(-0.75m, (small - large).ToDecimal());
            Assert.Equal(0.75m, (large - small).ToDecimal());
            Assert.Equal(3.375m, (small * large).ToDecimal());
            Assert.Equal(3.375m, (large * small).ToDecimal());
            Assert.Equal(1.5m, (large / small).ToDecimal());
            Assert.Equal(Fixed64.FromRaw((long)(((Int128)small.Raw << 48) / large.Raw)), small / large);
            Assert.Equal(0.75m, (large % small).ToDecimal());
            Assert.Equal(1.5m, (small % large).ToDecimal());
            Assert.True(small < large && large > small && small <= large && large >= small);
            Assert.True(small == widened && widened == small);
            Assert.True(small != large && large != small);
            Assert.Equal(40000m, (Fixed64.FromInt32(40001) - 1).ToDecimal());
            Assert.Equal(-40000m, (1 - Fixed64.FromInt32(40001)).ToDecimal());
            Assert.Equal(Fixed64.Half, 1 / Fixed64.FromInt32(2));
        }

        [Fact]
        public void IntegerScalingDoesNotPassThroughFloatOrNarrowFixedPoint()
        {
            const long scalar = 16777217;
            Assert.Equal(scalar, (Fixed64.FromRaw(1) * scalar).Raw);
            Assert.Equal(scalar, (scalar * Fixed64.FromRaw(1)).Raw);
            Assert.Equal((int)scalar, (Fixed32.FromRaw(1) * scalar).Raw);
            Assert.Equal(1, (Fixed32.FromRaw((int)scalar) / scalar).Raw);
            Assert.Equal(1, (Fixed64.FromRaw(scalar) / scalar).Raw);
            Assert.Equal(uint.MaxValue, (Fixed64.FromRaw(1) * uint.MaxValue).Raw);
            Assert.Equal(-1, (Fixed64.FromRaw(1) * ulong.MaxValue).Raw);
            Assert.Equal(0, (Fixed64.MinValue / ulong.MaxValue).Raw);
            Assert.Equal(0, (Fixed32.MinValue / ulong.MaxValue).Raw);
            Assert.Throws<DivideByZeroException>(() => Fixed64.One / 0UL);
            Assert.Throws<DivideByZeroException>(() => Fixed32.One / 0L);
        }

        [Fact]
        public void CheckedOperatorsAndNarrowingDetectOverflow()
        {
            Assert.Throws<OverflowException>(() => checked(Fixed32.MaxValue + Fixed32.One));
            Assert.Throws<OverflowException>(() => checked(-Fixed64.MinValue));
            Assert.Throws<OverflowException>(() => checked(Fixed64.MaxValue * Fixed32.FromInt32(2)));
            Assert.Throws<OverflowException>(() => checked(Fixed32.One / Fixed64.FromRaw(1)));
            Assert.Throws<OverflowException>(() => checked(Fixed32.MaxValue * 2L));
            Assert.Throws<OverflowException>(() => checked(Fixed64.One * ulong.MaxValue));
            Assert.Throws<OverflowException>(() => checked((Fixed32)Fixed64.FromInt32(32768)));
            Assert.Throws<OverflowException>(() => checked((Fixed64)long.MaxValue));
            Assert.Throws<OverflowException>(() => Fixed32.FromInt32Checked(32768));
            Assert.Equal(-1, checked((Fixed32)Fixed64.FromRaw(-1)).Raw);
            Assert.Equal(Fixed32.MinValue, unchecked(Fixed32.MaxValue + Fixed32.Epsilon32));
        }

        [Fact]
        public void DoubleScalingAndWideVectorScalingWork()
        {
            Assert.Equal(Fixed32.FromDouble(1.5), Fixed32.One * 1.5d);
            Assert.Equal(Fixed64.Half, Fixed64.One / 2d);
            Assert.Equal(Fixed64.MaxValue, Fixed64.One * double.MaxValue);
            Assert.Throws<ArgumentOutOfRangeException>(() => Fixed32.One * double.NaN);
            Assert.Throws<DivideByZeroException>(() => Fixed64.One / 0d);
            var vector = Vec2Fix32.FromInt32(3, -6);
            Assert.Equal(Vec2Fix32.FromDouble(1.5, -3), vector * Fixed64.Half);
            Assert.Equal(vector * Fixed64.Half, Fixed64.Half * vector);
            Assert.Equal(Vec2Fix32.FromDouble(1.5, -3), vector / Fixed64.FromInt32(2));
            Assert.Equal(Vec2Fix32.FromDouble(1.5, -3), vector * 0.5d);
            Assert.Equal(new Vec2Fix32(Fixed32.FromRaw(16777217)), new Vec2Fix32(Fixed32.FromRaw(1)) * 16777217L);
            Assert.Equal(vector, vector * 1UL);
            Assert.Equal(vector, vector / 1U);
            Assert.Throws<OverflowException>(() => Vec2Fix32.MaxValue * Fixed64.FromInt32(2));
        }

        [Fact]
        public void ParsingSupportsGenericContractsAndRoundTripsWideRawValues()
        {
            var culture = CultureInfo.InvariantCulture;
            long[] edges = [long.MinValue, long.MinValue + 1, -1, 0, 1, long.MaxValue - 1, long.MaxValue];
            Random random = new(72);
            Span<char> buffer = stackalloc char[64];
            foreach (long raw in edges.Concat(Enumerable.Range(0, 10000).Select(_ => random.NextInt64(long.MinValue, long.MaxValue))))
            {
                var value = Fixed64.FromRaw(raw);
                string text = value.ToString();
                Assert.Equal(value, ParseGeneric<Fixed64>(text));
                Assert.True(Fixed64.TryParse(text.AsSpan(), culture, out var parsed));
                Assert.Equal(value, parsed);
                Assert.True(value.TryFormat(buffer, out int written, default, culture));
                Assert.Equal(value, Fixed64.Parse(buffer[..written], culture));
            }
            Assert.Equal(Fixed32.Half, ParseGeneric<Fixed32>("0.5"));
            Assert.Equal(Fixed64.Half, Fixed64.Parse("0,5", CultureInfo.GetCultureInfo("ru-RU")));
            Assert.False(Fixed64.TryParse("2147483648", out _));
            Assert.False(Fixed64.TryParse("NaN", out _));
            Assert.False(Fixed32.TryParse((string?)null, out _));
            Assert.Throws<ArgumentNullException>(() => Fixed64.Parse((string)null!));
            Assert.Throws<FormatException>(() => Fixed32.Parse("invalid"));
            Assert.Throws<OverflowException>(() => Fixed64.Parse("2147483648", culture));
        }

        private static T ParseGeneric<T>(string text) where T : IParsable<T> => T.Parse(text, CultureInfo.InvariantCulture);
    }
}
