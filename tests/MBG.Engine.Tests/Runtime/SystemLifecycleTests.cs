using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Runtime;
using MBG.Engine.Scheduling;
using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;
using Xunit;

namespace MBG.Engine.Tests.Runtime
{
    public class SystemLifecycleTests
    {
        private struct Value { public int Number; }
        private sealed class Service : IDisposable
        {
            public bool Disposed;
            public void Dispose() => Disposed = true;
        }
        private sealed class SimpleSystem(Service service) : ITickSystem
        {
            public void Tick(in TickSystemContext context) => Assert.False(service.Disposed);
        }
        private delegate void Initialization(in SystemInitializationContext context);
        private sealed class Probe(string name, List<string> log) : ITickSystem, IFrameSystem
        {
            public Initialization? OnInitialize;
            public Action? OnTick, OnFrame, OnDispose;
            public void Initialize(in SystemInitializationContext context)
            {
                log.Add("init " + name);
                OnInitialize?.Invoke(in context);
            }
            public void Tick(in TickSystemContext context) { log.Add("tick " + name); OnTick?.Invoke(); }
            public void Frame(in FrameSystemContext context) { log.Add("frame " + name); OnFrame?.Invoke(); }
            public void Dispose() { log.Add("dispose " + name); OnDispose?.Invoke(); }
            // Identity, not user-defined equality, determines registration and ownership.
            public override bool Equals(object? obj) => obj is Probe;
            public override int GetHashCode() => 0;
        }

        private static SimulationHost Host(SequentialScheduler scheduler, World? world = null, ManualTimeSource? source = null)
            => new(world ?? new(), new(), TickRate.Default, source ?? new(), scheduler);

        [Fact]
        public void DefaultLifecycleNeedsNoBaseClassAndInjectedServiceRemainsCallerOwned()
        {
            using Service service = new();
            SequentialScheduler scheduler = new();
            scheduler.AddTickSystem(new SimpleSystem(service));
            ManualTimeSource source = new();
            using var host = Host(scheduler, source: source);
            source.Advance(TimeSpan.FromMilliseconds(20));
            host.Update();
            host.Dispose();
            Assert.False(service.Disposed);
        }

        [Fact]
        public void FirstFrameInitializesAllWithoutTicksAndDualPhaseInstanceIsOwnedOnce()
        {
            List<string> log = [];
            Probe a = new("a", log), b = new("b", log);
            SequentialScheduler scheduler = new();
            scheduler.AddFrameSystem(a);
            scheduler.AddTickSystem(b);
            scheduler.AddTickSystem(a);
            ManualTimeSource source = new();
            using var host = Host(scheduler, source: source);
            host.Update();
            host.Initialize();
            Assert.Equal(new[] { "init a", "init b", "frame a" }, log);
            source.Advance(TimeSpan.FromMilliseconds(20));
            host.Update();
            host.Dispose();
            host.Dispose();
            Assert.Equal(new[] { "init a", "init b", "frame a", "tick b", "tick a", "frame a", "dispose b", "dispose a" }, log);
            Assert.Throws<ObjectDisposedException>(host.Update);
            Assert.Throws<ObjectDisposedException>(host.Initialize);
        }

        [Fact]
        public void InitializationFailureUnwindsSuccessesThenAllRemainingResources()
        {
            List<string> log = [];
            World world = new();
            var entity = world.Create();
            world.Add(entity, new Value());
            var original = new ArithmeticException("initialize");
            var cleanup = new IOException("cleanup");
            bool partial = false;
            Probe a = new("a", log), b = new("b", log), c = new("c", log), d = new("d", log);
            c.OnInitialize = (in SystemInitializationContext context) =>
            {
                partial = true;
                context.World.Write<Value>(entity).Number = 42;
                context.PrepareQuery(QueryDescription.Create().WithAll<Value>().Build());
                Assert.Throws<InvalidOperationException>(() => world.Create());
                foreach (var chunk in context.World.Query<Value>())
                {
                    Assert.Equal(42, chunk.Read<Value>()[0].Number);
                    throw original;
                }
            };
            c.OnDispose = () => { Assert.True(partial); world.Create(); throw cleanup; };
            SequentialScheduler scheduler = new();
            foreach (var system in new[] { a, b, c, d }) scheduler.AddTickSystem(system);
            using var host = Host(scheduler, world);
            var error = Assert.Throws<AggregateException>(host.Update);
            Assert.Equal(new Exception[] { original, cleanup }, error.InnerExceptions);
            Assert.Equal(new[] { "init a", "init b", "init c", "dispose b", "dispose a", "dispose d", "dispose c" }, log);
            Assert.Equal(0UL, host.Clock.Current.Tick);
            Assert.Throws<InvalidOperationException>(host.Update);
            Assert.Throws<InvalidOperationException>(host.Initialize);
            Assert.Throws<InvalidOperationException>(() => scheduler.AddFrameSystem(a));
            host.Dispose();
            Assert.Equal(7, log.Count);
            Assert.Equal(42, world.Read<Value>(entity).Number);
        }

        [Fact]
        public void OriginalInitializationExceptionIsPreservedWithoutCleanupErrors()
        {
            Probe system = new("a", []);
            var original = new ArithmeticException();
            system.OnInitialize = (in SystemInitializationContext _) => throw original;
            SequentialScheduler scheduler = new();
            scheduler.AddTickSystem(system);
            using var host = Host(scheduler);
            Assert.Same(original, Assert.Throws<ArithmeticException>(host.Initialize));
            host.World.Create();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void DisposeAttemptsEveryInstanceOnceEvenBeforeInitialization(bool initialize)
        {
            List<string> log = [];
            Probe a = new("a", log), b = new("b", log);
            var first = new IOException();
            var second = new ArithmeticException();
            a.OnDispose = () => throw second;
            b.OnDispose = () => throw first;
            SequentialScheduler scheduler = new();
            scheduler.AddTickSystem(a);
            scheduler.AddFrameSystem(b);
            var host = Host(scheduler);
            var entity = host.World.Create();
            if (initialize) host.Initialize();
            var error = Assert.Throws<AggregateException>(host.Dispose);
            Assert.Equal(new Exception[] { first, second }, error.InnerExceptions);
            host.Dispose();
            Assert.Equal(new[] { "dispose b", "dispose a" }, log.Where(x => x.StartsWith("dispose")));
            Assert.True(host.World.IsAlive(entity));
            Assert.Throws<InvalidOperationException>(() => scheduler.AddTickSystem(b));
            Assert.Throws<ObjectDisposedException>(host.Update);
        }

        [Fact]
        public void RegistrationIsIdentityBasedAndClosesBeforeInitializationCallback()
        {
            SequentialScheduler scheduler = new();
            Probe a = new("a", []), b = new("b", []);
            scheduler.AddTickSystem(a);
            scheduler.AddTickSystem(b);
            scheduler.AddFrameSystem(a);
            Assert.Throws<ArgumentException>(() => scheduler.AddTickSystem(a));
            Assert.Throws<ArgumentException>(() => scheduler.AddFrameSystem(a));
            a.OnInitialize = (in SystemInitializationContext _) =>
                Assert.Throws<InvalidOperationException>(() => scheduler.AddFrameSystem(b));
            using var host = Host(scheduler);
            host.Initialize();
            Assert.Throws<InvalidOperationException>(() => scheduler.AddFrameSystem(b));
            Assert.Throws<InvalidOperationException>(() => Host(scheduler));
        }

        [Fact]
        public void AllCallbacksRejectReentrantLifecycleAndUpdate()
        {
            SequentialScheduler scheduler = new();
            Probe system = new("a", []);
            scheduler.AddTickSystem(system);
            scheduler.AddFrameSystem(system);
            ManualTimeSource source = new();
            using var host = Host(scheduler, source: source);
            int calls = 0;
            void Check()
            {
                calls++;
                Assert.Throws<InvalidOperationException>(host.Initialize);
                Assert.Throws<InvalidOperationException>(host.Update);
                Assert.Throws<InvalidOperationException>(host.Dispose);
            }
            system.OnInitialize = (in SystemInitializationContext _) => Check();
            system.OnTick = system.OnFrame = system.OnDispose = Check;
            source.Advance(TimeSpan.FromMilliseconds(20));
            host.Update();
            host.Dispose();
            Assert.Equal(4, calls);
        }

        [Fact]
        public void ActiveQueryRejectsLifecycleWithoutClosingRegistrationOrDisposing()
        {
            SequentialScheduler scheduler = new();
            List<string> log = [];
            using var host = Host(scheduler);
            var iteration = host.World.Access.Query<Value>().GetEnumerator();
            try
            {
                Assert.Throws<InvalidOperationException>(host.Initialize);
                Assert.Throws<InvalidOperationException>(host.Dispose);
                scheduler.AddTickSystem(new Probe("a", log));
                Assert.Empty(log);
            }
            finally { iteration.Dispose(); }
            host.Initialize();
            host.Dispose();
            Assert.Equal(new[] { "init a", "dispose a" }, log);
        }

        [Fact]
        public void SeparateSessionsHaveSeparateInstancesAndLifetimes()
        {
            List<string> first = [], second = [];
            SequentialScheduler one = new(), two = new();
            one.AddFrameSystem(new Probe("one", first));
            two.AddFrameSystem(new Probe("two", second));
            using var a = Host(one);
            using var b = Host(two);
            a.World.Create();
            a.Update();
            a.Dispose();
            Assert.Empty(second);
            b.Update();
            b.Update();
            Assert.Equal(0, b.World.EntityCount);
            Assert.Equal(1, a.World.EntityCount);
            Assert.Equal(new[] { "init one", "frame one", "dispose one" }, first);
            Assert.Equal(new[] { "init two", "frame two", "frame two" }, second);
        }
    }
}
