using BenchmarkDotNet.Attributes;
using MBG.Core.Mathematics.FixedPoint;

namespace MBG.Core.Benchmarks
{
    [MemoryDiagnoser]
    [InProcess]
    public sealed class SquareRootBenchmarks
    {
        private readonly Fixed64[] values = [.. Enumerable.Range(0, 256).Select(static i => Fixed64.FromRaw(i == 0 ? 1 : long.MaxValue / 256 * i))];

        [Benchmark(Baseline = true)]
        public long IntegerNewton()
        {
            long sum = 0;
            foreach (var value in values)
            {
                UInt128 n = (UInt128)(ulong)value.Raw << 32;
                int bits = 128 - (int)UInt128.LeadingZeroCount(n);
                UInt128 x = (UInt128)1 << ((bits + 1) / 2);
                while (true)
                {
                    UInt128 y = (x + n / x) >> 1;
                    if (y >= x) break;
                    x = y;
                }
                while (x * x > n) x--;
                sum = unchecked(sum + (long)x);
            }
            return sum;
        }

        [Benchmark]
        public long CorrectedHardwareEstimate()
        {
            long sum = 0;
            foreach (var value in values) sum = unchecked(sum + FixedMath.Sqrt(value).Raw);
            return sum;
        }
    }
}
