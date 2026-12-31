using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Commands.Deferred;
using MBG.Engine.Runtime;
using MBG.Engine.Scheduling;
using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;
using Xunit;

namespace MBG.Engine.Tests.Runtime
{
    public class CreationResultReuseTests
    {
        private sealed class AllocationProbe(bool create) : ITickSystem
        {
            public void Tick(in TickSystemContext context)
            {
                if (!create) return;
                var ticket = context.Commands.Create();
                context.Commands.Destroy(ticket);
            }
        }

        private sealed class Producer : ITickSystem
        {
            public DeferredEntity Ticket;
            public DeferredEntity Skipped;
            public DeferredEntityResolver Resolver;
            public bool FailSystem;
            public bool FailPlayback;

            public void Tick(in TickSystemContext context)
            {
                Resolver = context.CreatedEntities;
                Ticket = context.Commands.Create();
                if (FailSystem) throw new ArithmeticException();
                if (FailPlayback) context.Commands.Set(Ticket, 42);
                Skipped = context.Commands.Create();
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void WarmTicksReuseResultStorageWithoutAllocations(bool create)
        {
            SequentialScheduler scheduler = new();
            scheduler.AddTickSystem(new AllocationProbe(create));
            ManualTimeSource source = new();
            using SimulationHost host = new(new(), TickRate.Default, source, scheduler);
            void Tick()
            {
                source.Advance(TimeSpan.FromMilliseconds(20));
                host.Update();
            }

            for (int i = 0; i < 1000; i++) Tick();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) Tick();
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(0, allocated);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void RetainedResolversCannotReadNewBatchesIncludingPartialPlayback(bool failPlayback)
        {
            World world = new();
            SequentialScheduler scheduler = new();
            Producer first = new() { FailPlayback = failPlayback };
            Producer later = new();
            scheduler.AddTickSystem(first);
            scheduler.AddTickSystem(later);
            ManualTimeSource source = new();
            using SimulationHost host = new(world, new(), TickRate.Default, source, scheduler);
            source.Advance(TimeSpan.FromMilliseconds(20));
            if (failPlayback) Assert.Throws<InvalidOperationException>(host.Update);
            else host.Update();
            var oldest = first.Resolver;
            var ticket = first.Ticket;
            var skipped = first.Skipped;
            var laterTicket = later.Ticket;
            Assert.False(oldest.TryResolve(ticket, out _));
            first.FailPlayback = false;

            // Inspect the next tick's live view before its finally invalidates it.
            var results = GetResults(scheduler);
            var live = results.Resolver;
            Assert.True(live.TryResolve(ticket, out var entity));
            Assert.True(world.IsAlive(entity));
            Assert.Equal(!failPlayback, live.TryResolve(skipped, out _));
            Assert.Equal(!failPlayback, live.TryResolve(laterTicket, out _));
            for (int i = 0; i < 10; i++)
            {
                source.Advance(TimeSpan.FromMilliseconds(20));
                host.Update();
                Assert.False(oldest.TryResolve(first.Ticket, out _));
                Assert.False(live.TryResolve(first.Ticket, out _));
                Assert.False(live.TryResolve(ticket, out _));
            }
            var beforeDispose = results.Resolver;
            Assert.True(beforeDispose.TryResolve(first.Ticket, out _));
            host.Dispose();
            Assert.False(beforeDispose.TryResolve(first.Ticket, out _));
            Assert.False(results.Resolver.TryResolve(first.Ticket, out _));
        }

        [Fact]
        public void SystemExceptionExpiresPreviousResultsAndDiscardsAllPendingCreates()
        {
            World world = new();
            SequentialScheduler scheduler = new();
            Producer producer = new();
            scheduler.AddTickSystem(producer);
            ManualTimeSource source = new();
            using SimulationHost host = new(world, new(), TickRate.Default, source, scheduler);
            source.Advance(TimeSpan.FromMilliseconds(20)); host.Update();
            var results = GetResults(scheduler);
            var previous = results.Resolver;
            var ticket = producer.Ticket;
            Assert.True(previous.TryResolve(ticket, out _));
            producer.FailSystem = true;
            source.Advance(TimeSpan.FromMilliseconds(20));
            Assert.Throws<ArithmeticException>(host.Update);
            var discarded = producer.Ticket;
            Assert.False(previous.TryResolve(ticket, out _));
            Assert.False(results.Resolver.TryResolve(discarded, out _));
            Assert.Equal(2, world.EntityCount);
            producer.FailSystem = false;
            source.Advance(TimeSpan.FromMilliseconds(20)); host.Update();
            Assert.True(results.Resolver.TryResolve(producer.Ticket, out _));
            Assert.False(producer.Resolver.TryResolve(producer.Ticket, out _));
            Assert.False(previous.TryResolve(producer.Ticket, out _));
            Assert.False(results.Resolver.TryResolve(discarded, out _));
            Assert.Equal(4, world.EntityCount);
        }

        // Access the live storage to verify disposal and failure boundaries outside system execution.
        private static DeferredEntityResults GetResults(SequentialScheduler scheduler) =>
            (DeferredEntityResults)typeof(SequentialScheduler).GetField("_results",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(scheduler)!;
    }
}
