using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Normalized;
using MBG.Core.Mathematics.Vectors;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;
using Xunit;

namespace MBG.Engine.Tests.Runtime
{
    public class SimulationClockTests
    {
        [Fact]
        public void PresentationWeightFeedsCoreInterpolation()
        {
            ManualTimeSource source = new();
            SimulationClock clock = new(new TickRate(2), source);
            Assert.Equal(Norm16.Zero, clock.GetSnapshot().InterpolationWeight);
            source.Advance(TimeSpan.FromSeconds(0.25));
            Assert.Equal(0, clock.Advance());
            var frame = clock.GetSnapshot();
            Assert.Equal(Norm16.Half, frame.InterpolationWeight);
            var position = Vec2Fix32.Lerp(Vec2Fix32.Zero, Vec2Fix32.FromInt32(10, 0), frame.InterpolationWeight);
            Assert.InRange(position.X.ToDouble(), 4.999, 5);
            Assert.Equal(Norm16.One, new FrameTime(Fixed64.Zero, Fixed64.One, default).InterpolationWeight);
            Assert.Throws<ArgumentOutOfRangeException>(() => new FrameTime(Fixed64.Zero, Fixed64.MinusOne, default));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FrameTime(Fixed64.Zero, Fixed64.One + Fixed64.Epsilon64, default));
        }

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
            Assert.Equal(Fixed64.MaxValue, clock.GetSnapshot().FrameDeltaTime);

            Int128 raw = ((Int128)long.MaxValue - long.MinValue) * Fixed64.OneRaw / TimeSpan.TicksPerSecond;
            var remainder = Fixed64.FromRaw((long)(raw % rate.DeltaTime.Raw));
            Assert.Equal(remainder / rate.DeltaTime, clock.GetSnapshot().InterpolationAlpha);
            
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
            Assert.Equal(Fixed64.Half, clock.GetSnapshot().InterpolationAlpha);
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
            
            Assert.Equal(Fixed64.Zero, clock.GetSnapshot().InterpolationAlpha);
            Assert.False(clock.TryStep(out _));
            Assert.Equal(2, clock.AdvanceClamped(2));
            Assert.Equal(Fixed64.Half, clock.GetSnapshot().InterpolationAlpha);
        }

        [Fact]
        public void ClampingDropsWholeTicksButRetainsFractionForNextAdvance()
        {
            ManualTimeSource source = new();
            SimulationClock clock = new(new TickRate(2), source);
            source.Advance(TimeSpan.FromSeconds(100.25));
            Assert.Equal(2, clock.AdvanceClamped(2));
            Assert.Equal(Fixed64.Half, clock.GetSnapshot().InterpolationAlpha);

            Assert.True(clock.TryStep(out _));
            Assert.True(clock.TryStep(out _));
            Assert.False(clock.TryStep(out _));
            
            source.Advance(TimeSpan.FromSeconds(0.25));
            Assert.Equal(1, clock.Advance());
            Assert.True(clock.TryStep(out var context));
            
            Assert.Equal(3UL, context.Tick);
            Assert.Equal(Fixed64.Zero, clock.GetSnapshot().InterpolationAlpha);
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
                Assert.Equal(Fixed64.Half, clock.GetSnapshot().InterpolationAlpha);
            }
            source.Elapsed = TimeSpan.FromSeconds(1);
            
            Assert.Equal(1, clock.Advance());
            Assert.True(clock.TryStep(out var context));
            
            Assert.Equal(Fixed64.One, context.Elapsed);
            Assert.Equal(Fixed64.Zero, clock.GetSnapshot().InterpolationAlpha);
        }

        [Theory]
        [InlineData(2147483648UL)]
        [InlineData(4294967296UL)]
        public void ElapsedSupportsLargeTickCounts(ulong tick)
        {
            var context = new TickTime(tick, Fixed64.FromRaw(Fixed64.OneRaw / 4));
            Assert.Equal(Fixed64.FromInt64((long)(tick / 4)), context.Elapsed);
        }

        [Fact]
        public void ElapsedChecksFinalRawRange()
        {
            Assert.Equal(Fixed64.MaxValue, new TickTime((ulong)long.MaxValue, Fixed64.FromRaw(1)).Elapsed);

            var error = Assert.Throws<OverflowException>(() => new TickTime(1UL << 31, Fixed64.One));
            Assert.Contains("TickTime.Elapsed", error.Message);
            
            Assert.Throws<OverflowException>(() => new TickTime(ulong.MaxValue, Fixed64.MaxValue));
            Assert.Throws<OverflowException>(() => new TickTime(ulong.MaxValue, Fixed64.MinValue));
        }
    }
}
