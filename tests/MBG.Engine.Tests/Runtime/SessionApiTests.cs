using MBG.Core.Mathematics.FixedPoint;
using MBG.Engine.Ecs;
using MBG.Engine.Runtime;
using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;
using Xunit;

namespace MBG.Engine.Tests.Runtime
{
    public class SessionApiTests
    {
        private sealed class Probe(string name, List<string> log) : ITickSystem, IFrameSystem
        {
            public readonly List<TickTime> Ticks = [];
            public readonly List<FrameTime> Frames = [];
            public bool FailTick, FailFrame;
            public void Initialize(in SystemInitializationContext context) => log.Add("init " + name);
            public void Tick(in TickSystemContext context)
            {
                log.Add("tick " + name);
                Ticks.Add(context.Time);
                if (FailTick) throw new ArithmeticException();
            }
            public void Frame(in FrameSystemContext context)
            {
                log.Add("frame " + name);
                Frames.Add(context.Time);
                if (FailFrame) throw new ArithmeticException();
            }
            public void Dispose() => log.Add("dispose " + name);
            public override bool Equals(object? obj) => obj is Probe;
            public override int GetHashCode() => 0;
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(0.25, 0)]
        [InlineData(0.75, 1)]
        [InlineData(1.75, 3)]
        [InlineData(10.25, 5)]
        public void FrameDeltaIsRealTimeRegardlessOfTickCount(double seconds, int ticks)
        {
            ManualTimeSource source = new() { Elapsed = TimeSpan.FromSeconds(100) };
            Probe probe = new("p", []);
            using var host = SimulationHost.CreateBuilder().WithTickRate(2)
                .WithTimeSource(source).AddSystem(probe).Build();
            Assert.Empty(probe.Frames);
            source.Advance(TimeSpan.FromSeconds(seconds));
            host.Update();
            var frame = Assert.Single(probe.Frames);
            Assert.Equal(Fixed64.FromTimeSpan(TimeSpan.FromSeconds(seconds)), frame.FrameDeltaTime);
            Assert.Equal(ticks, probe.Ticks.Count);
            Assert.Equal((ulong)ticks, frame.SimulationTime.Tick);
            Assert.Equal(Fixed64.Half, frame.SimulationTime.DeltaTime);
            Assert.Equal(Fixed64.FromInt64(ticks) * Fixed64.Half, frame.SimulationTime.Elapsed);
            Assert.Equal(seconds == 0 ? Fixed64.Zero : Fixed64.Half, frame.InterpolationAlpha);
            Assert.Equal(host.Clock.Current, frame.SimulationTime);
            host.Update();
            Assert.Equal(Fixed64.Zero, probe.Frames[1].FrameDeltaTime);
            Assert.Equal(frame.SimulationTime, probe.Frames[1].SimulationTime);
            Assert.Equal(frame.InterpolationAlpha, probe.Frames[1].InterpolationAlpha);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void UpdateFailureConsumesSampleAndResumeUsesOnlyNewRealTime(bool frameFailure)
        {
            ManualTimeSource source = new();
            Probe probe = new("p", []) { FailTick = !frameFailure, FailFrame = frameFailure };
            using var host = SimulationHost.CreateBuilder().WithTimeSource(source)
                .WithTickRate(2).AddSystem(probe).Build();
            source.Advance(TimeSpan.FromSeconds(1.75));
            Assert.Throws<ArithmeticException>(host.Update);
            var failed = host.Clock.GetSnapshot();
            Assert.Equal(Fixed64.FromTimeSpan(TimeSpan.FromSeconds(1.75)), failed.FrameDeltaTime);
            Assert.Equal(frameFailure ? 3UL : 1UL, failed.SimulationTime.Tick);
            Assert.Equal(Fixed64.Half, failed.InterpolationAlpha);
            probe.FailTick = probe.FailFrame = false;
            source.Advance(TimeSpan.FromSeconds(0.125));
            host.Update();
            var resumed = probe.Frames.Last();
            Assert.Equal(Fixed64.FromTimeSpan(TimeSpan.FromSeconds(0.125)), resumed.FrameDeltaTime);
            Assert.Equal(3UL, resumed.SimulationTime.Tick);
            Assert.Equal(Fixed64.FromTimeSpan(TimeSpan.FromSeconds(0.75)), resumed.InterpolationAlpha);
            Assert.Equal(Fixed64.Half, failed.InterpolationAlpha); // captured value stays immutable
        }

        private sealed class CountingSource : ITimeSource
        {
            public int Reads;
            public bool Fail;
            public TimeSpan Elapsed
            {
                get
                {
                    Reads++;
                    if (Fail) throw new IOException();
                    return TimeSpan.FromSeconds(Reads * 0.75);
                }
            }
        }

        [Fact]
        public void OneSourceSampleDrivesFrameAndClockAndInitializeDoesNotRebase()
        {
            CountingSource source = new();
            Probe probe = new("p", []);
            using var host = SimulationHost.CreateBuilder().WithTimeSource(source)
                .WithTickRate(2).AddSystem(probe).Build();
            Assert.Equal(1, source.Reads);
            host.Initialize();
            Assert.Equal(1, source.Reads);
            host.Update();
            Assert.Equal(2, source.Reads);
            var frame = Assert.Single(probe.Frames);
            Assert.Equal(Fixed64.FromTimeSpan(TimeSpan.FromSeconds(0.75)), frame.FrameDeltaTime);
            Assert.Equal(1UL, frame.SimulationTime.Tick);
            Assert.Equal(Fixed64.Half, frame.InterpolationAlpha);
            source.Fail = true;
            Assert.Throws<IOException>(host.Update);
            Assert.Equal(frame, host.Clock.GetSnapshot());
        }

        [Fact]
        public void BackwardSamplesDoNotRecountRealTime()
        {
            ManualTimeSource source = new();
            using var host = SimulationHost.CreateBuilder().WithTimeSource(source).WithTickRate(2).Build();
            foreach (var (now, delta) in new[] { (0.75, 0.75), (0.25, 0), (0.5, 0), (1.0, 0.25) })
            {
                source.Elapsed = TimeSpan.FromSeconds(now);
                host.Update();
                Assert.Equal(Fixed64.FromTimeSpan(TimeSpan.FromSeconds(delta)), host.Clock.GetSnapshot().FrameDeltaTime);
            }
            Assert.Equal(2UL, host.Clock.Current.Tick);
        }

        [Fact]
        public void BuilderPreservesIdentityOrderWorldPolicyAndSingleLifecycle()
        {
            World world = new();
            var entity = world.Create();
            ManualTimeSource source = new();
            List<string> log = [];
            Probe a = new("a", log), b = new("b", log);
            var builder = SimulationHost.CreateBuilder().WithWorld(world).WithTimeSource(source)
                .WithTickRate(2).WithPolicy(new() { MaxTicksPerFrame = 1 }).AddSystem(a).AddSystem(b);
            Assert.Throws<ArgumentException>(() => builder.AddSystem(a));
            using var host = builder.Build();
            Assert.Empty(log);
            Assert.Same(world, host.World);
            source.Advance(TimeSpan.FromSeconds(2));
            host.Update();
            host.Initialize();
            host.Dispose();
            host.Dispose();
            Assert.Equal(new[] { "init a", "init b", "tick a", "tick b", "frame a", "frame b", "dispose b", "dispose a" }, log);
            Assert.True(world.IsAlive(entity));
            Assert.Throws<InvalidOperationException>(() => builder.Build());
            Assert.Throws<InvalidOperationException>(() => builder.AddSystem(new Probe("c", log)));
            Assert.Throws<InvalidOperationException>(() => builder.WithTickRate(10));
        }

        [Fact]
        public void BuildFailureRetainsCallerOwnershipAndAllowsRetry()
        {
            List<string> log = [];
            Probe probe = new("p", log);
            CountingSource source = new() { Fail = true };
            SimulationPolicy policy = new() { MaxTicksPerFrame = 0 };
            var builder = SimulationHost.CreateBuilder().WithPolicy(policy).WithTimeSource(source).AddSystem(probe);
            Assert.Throws<ArgumentOutOfRangeException>(() => builder.Build());
            policy.MaxTicksPerFrame = 5;
            Assert.Throws<IOException>(() => builder.Build());
            Assert.Empty(log);
            source.Fail = false;
            using var host = builder.Build();
            Assert.Empty(log);
            host.Dispose();
            Assert.Equal(new[] { "dispose p" }, log);
        }

        [Fact]
        public void DefaultHostGetsTimeWithoutStartAndExplicitStopwatchStaysStopped()
        {
            using var host = SimulationHost.CreateBuilder().Build();
            Assert.NotNull(host.World);
            Assert.True(SpinWait.SpinUntil(() =>
            {
                host.Update();
                return host.Clock.Current.Tick > 0;
            }, TimeSpan.FromSeconds(5)));

            StopwatchTimeSource source = new();
            using var explicitHost = SimulationHost.CreateBuilder().WithTimeSource(source).Build();
            explicitHost.Update();
            Assert.Equal(TimeSpan.Zero, source.Elapsed);
            Assert.Equal(Fixed64.Zero, explicitHost.Clock.GetSnapshot().FrameDeltaTime);
        }
    }
}
