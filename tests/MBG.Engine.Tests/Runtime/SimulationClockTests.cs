using MBG.Core.Mathematics.FixedPoint;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;
using Xunit;

namespace MBG.Engine.Tests.Runtime
{
    public class SimulationClockTests
    {
        [Fact]
        public void DefaultRateIsRejected()
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationClock(default, new ManualTimeSource()));
            Assert.Equal("rate", error.ParamName);
        }

        [Fact]
        public void ClampedAdvanceHandlesEntireTimeSpanRangeAndKeepsRemainder()
        {
            ManualTimeSource source = new() { Elapsed = TimeSpan.MinValue };
            TickRate rate = new(int.MaxValue);
            SimulationClock clock = new(rate, source);
            source.Elapsed = TimeSpan.MaxValue;

            Assert.Equal(3, clock.AdvanceClamped(3));

            Int128 raw = ((Int128)long.MaxValue - long.MinValue) * Fixed64.OneRaw / TimeSpan.TicksPerSecond;
            var remainder = Fixed64.FromRaw((long)(raw % rate.DeltaTime.Raw));
            Assert.Equal(remainder / rate.DeltaTime, clock.Current.Alpha);
            
            for (int i = 0; i < 3; i++) Assert.True(clock.TryStep(out _));

            Assert.False(clock.TryStep(out _));
            Assert.Equal(0, clock.AdvanceClamped(3));
        }

        [Fact]
        public void AdvanceExtractsLargeCountArithmetically()
        {
            ManualTimeSource source = new();
            SimulationClock clock = new(new TickRate(2), source);
            source.Elapsed = TimeSpan.FromSeconds(1_000_000_000.25);

            Assert.Equal(2_000_000_000, clock.Advance());
            Assert.Equal(Fixed64.Half, clock.Current.Alpha);
            Assert.Equal(0, clock.AdvanceClamped(1));
            Assert.True(clock.TryStep(out _));
            Assert.False(clock.TryStep(out _));
        }

        [Fact]
        public void AdvanceCountOverflowDoesNotConsumeTime()
        {
            ManualTimeSource source = new();
            SimulationClock clock = new(new TickRate(2), source);
            
            source.Elapsed = TimeSpan.FromSeconds(2_000_000_000.25);
            Assert.Throws<OverflowException>(() => clock.Advance());
            
            Assert.Equal(Fixed64.Zero, clock.Current.Alpha);
            Assert.False(clock.TryStep(out _));
            Assert.Equal(2, clock.AdvanceClamped(2));
            Assert.Equal(Fixed64.Half, clock.Current.Alpha);
        }

        [Fact]
        public void ClampingDropsWholeTicksButRetainsFractionForNextAdvance()
        {
            ManualTimeSource source = new();
            SimulationClock clock = new(new TickRate(2), source);
            source.Advance(TimeSpan.FromSeconds(100.25));
            Assert.Equal(2, clock.AdvanceClamped(2));
            Assert.Equal(Fixed64.Half, clock.Current.Alpha);

            Assert.True(clock.TryStep(out _));
            Assert.True(clock.TryStep(out _));
            Assert.False(clock.TryStep(out _));
            
            source.Advance(TimeSpan.FromSeconds(0.25));
            Assert.Equal(1, clock.Advance());
            Assert.True(clock.TryStep(out var context));
            
            Assert.Equal(3UL, context.Tick);
            Assert.Equal(Fixed64.Zero, context.Alpha);
        }

        [Fact]
        public void BackwardSourceAndResetDoNotRecountPreviouslyAcceptedTime()
        {
            ManualTimeSource source = new();
            SimulationClock clock = new(new TickRate(2), source);
            source.Elapsed = TimeSpan.FromSeconds(0.75);
            Assert.Equal(1, clock.Advance());

            Assert.True(clock.TryStep(out _));
            
            foreach (double seconds in new[] { 0.5, 0, 0.25, 0.75 })
            {
                source.Elapsed = TimeSpan.FromSeconds(seconds);
                Assert.Equal(0, clock.Advance());
                Assert.False(clock.TryStep(out _));
                Assert.Equal(Fixed64.Half, clock.Current.Alpha);
            }
            source.Elapsed = TimeSpan.FromSeconds(1);
            
            Assert.Equal(1, clock.Advance());
            Assert.True(clock.TryStep(out var context));
            
            Assert.Equal(Fixed64.One, context.Elapsed);
            Assert.Equal(Fixed64.Zero, context.Alpha);
        }

        [Theory]
        [InlineData(2147483648UL)]
        [InlineData(4294967296UL)]
        public void ElapsedSupportsLargeTickCounts(ulong tick)
        {
            var context = new TickContext(tick, Fixed64.FromRaw(Fixed64.OneRaw / 4), Fixed64.Zero);
            Assert.Equal(Fixed64.FromInt64((long)(tick / 4)), context.Elapsed);
        }

        [Fact]
        public void ElapsedChecksFinalRawRange()
        {
            Assert.Equal(Fixed64.MaxValue, new TickContext((ulong)long.MaxValue, Fixed64.FromRaw(1), default).Elapsed);

            var error = Assert.Throws<OverflowException>(() => new TickContext(1UL << 31, Fixed64.One, default));
            Assert.Contains("TickContext.Elapsed", error.Message);
            
            Assert.Throws<OverflowException>(() => new TickContext(ulong.MaxValue, Fixed64.MaxValue, default));
            Assert.Throws<OverflowException>(() => new TickContext(ulong.MaxValue, Fixed64.MinValue, default));
        }
    }
}
