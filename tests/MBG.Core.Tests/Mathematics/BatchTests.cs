using MBG.Core.Mathematics.Batch;
using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using System.Runtime.InteropServices;
using Xunit;

namespace MBG.Core.Tests.Mathematics
{
    public class BatchTests
    {
        [Fact]
        public void FixedArithmeticMatchesScalarWithWrappingAndAliasing()
        {
            Random random = new(5729);
            foreach (int count in new[] { 0, 1, 3, 4, 7, 8, 9, 15, 16, 17, 257 })
            {
                var a = Enumerable.Range(0, count).Select(i => Fixed32.FromRaw(i % 3 == 0 ? int.MinValue : (int)random.NextInt64(int.MinValue, (long)int.MaxValue + 1))).ToArray();
                var b = Enumerable.Range(0, count).Select(i => Fixed32.FromRaw(i % 3 == 0 ? int.MaxValue : random.Next())).ToArray();
                var result = new Fixed32[count + 1];
                result[count] = Fixed32.One;
                FixedBatch.Add(a, b, result);
                Assert.Equal(a.Zip(b, (x, y) => x + y), result.Take(count));
                FixedBatch.Subtract(a, b, result);
                Assert.Equal(a.Zip(b, (x, y) => x - y), result.Take(count));
                foreach (var scale in new[] { Fixed32.Zero, Fixed32.One, Fixed32.Half, Fixed32.MinValue, Fixed32.MaxValue, Fixed32.FromRaw(-1234567) })
                {
                    FixedBatch.Scale(a, scale, result);
                    Assert.Equal(a.Select(x => x * scale), result.Take(count));
                    FixedBatch.AddScaled(a, b, scale, result);
                    Assert.Equal(a.Zip(b, (x, y) => x + y * scale), result.Take(count));
                    var alias = b.ToArray();
                    FixedBatch.AddScaled(a, alias, scale, alias);
                    Assert.Equal(result.Take(count), alias);
                    alias = a.ToArray();
                    FixedBatch.Scale(alias, scale, alias);
                    Assert.Equal(a.Select(x => x * scale), alias);
                }
                Assert.Equal(Fixed32.One, result[count]);

                var a64 = a.Select(x => Fixed64.FromRaw(unchecked((long)x.Raw << 32))).ToArray();
                var b64 = b.Select(x => Fixed64.FromRaw(unchecked(((long)x.Raw << 32) | 0xffffffffL))).ToArray();
                var result64 = new Fixed64[count + 1];
                result64[count] = Fixed64.One;
                FixedBatch.Add(a64, b64, result64);
                Assert.Equal(a64.Zip(b64, (x, y) => x + y), result64.Take(count));
                FixedBatch.Subtract(a64, b64, result64);
                Assert.Equal(a64.Zip(b64, (x, y) => x - y), result64.Take(count));
                var expected = a64.Zip(b64, (x, y) => x - y).ToArray();
                FixedBatch.Subtract(a64, b64, b64);
                Assert.Equal(expected, b64);
                Assert.Equal(Fixed64.One, result64[count]);
            }
        }

        [Fact]
        public void LengthsAndDistancesHandleExtremeCoordinatesAndReinterpretedInPlaceOutput()
        {
            Random random = new(42);
            foreach (int count in new[] { 0, 1, 3, 4, 5, 7, 8, 9, 257 })
            {
                var values = Enumerable.Range(0, count).Select(i => (i % 4) switch
                {
                    0 => Vec2Fix32.MinValue,
                    1 => Vec2Fix32.MaxValue,
                    2 => Vec2Fix32.FromInt32(3, -4),
                    _ => new Vec2Fix32(Fixed32.FromRaw(random.Next()), Fixed32.FromRaw(-random.Next()))
                }).ToArray();
                var right = Enumerable.Repeat(Vec2Fix32.MaxValue, count).ToArray();
                var result = Enumerable.Repeat(Fixed64.One, count + 1).ToArray();
                Vec2Fix32Batch.GetLengths64(values, result);
                Assert.Equal(values.Select(x => x.Length64), result.Take(count));
                Vec2Fix32Batch.GetDistances64(values, right, result);
                Assert.Equal(values.Select(x => Vec2Fix32.Distance(x, Vec2Fix32.MaxValue)), result.Take(count));
                Assert.Equal(Fixed64.One, result[count]);
                var alias = values.ToArray();
                Vec2Fix32Batch.GetLengths64(alias, MemoryMarshal.Cast<Vec2Fix32, Fixed64>(alias));
                Assert.Equal(values.Select(x => x.Length64), MemoryMarshal.Cast<Vec2Fix32, Fixed64>(alias).ToArray());
                alias = right.ToArray();
                Vec2Fix32Batch.GetDistances64(values, alias, MemoryMarshal.Cast<Vec2Fix32, Fixed64>(alias));
                Assert.Equal(result.Take(count), MemoryMarshal.Cast<Vec2Fix32, Fixed64>(alias).ToArray());
            }
        }

        [Fact]
        public void InvalidBuffersAreRejectedBeforeWriting()
        {
            var values = Enumerable.Repeat(Fixed32.One, 16).ToArray();
            var original = values.ToArray();
            Assert.Throws<ArgumentException>(() => FixedBatch.Scale(values.AsSpan(0, 8), Fixed32.Half, values.AsSpan(1, 8)));
            Assert.Throws<ArgumentException>(() => FixedBatch.Add(values, values.AsSpan(1), values));
            Assert.Throws<ArgumentException>(() => FixedBatch.AddScaled(values, values, Fixed32.One, values.AsSpan(1)));
            Assert.Equal(original, values);
            var vectors = Enumerable.Repeat(Vec2Fix32.One, 16).ToArray();
            Assert.Throws<ArgumentException>(() => Vec2Fix32Batch.GetLengths64(vectors.AsSpan(0, 8), MemoryMarshal.Cast<Vec2Fix32, Fixed64>(vectors.AsSpan(1, 8))));
            Assert.Throws<ArgumentException>(() => Vec2Fix32Batch.GetLengths64(vectors, new Fixed64[15]));
            Assert.Throws<ArgumentException>(() => Vec2Fix32Batch.GetDistances64(vectors, vectors.AsSpan(1), new Fixed64[16]));
            Assert.All(vectors, x => Assert.Equal(Vec2Fix32.One, x));
        }
    }
}
