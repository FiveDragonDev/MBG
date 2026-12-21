using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Access;
using MBG.Engine.Ecs.Commands;
using MBG.Engine.Ecs.Commands.Deferred;
using MBG.Engine.Ecs.Entities;
using MBG.Engine.Runtime;
using MBG.Engine.Scheduling;
using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;
using Xunit;

namespace MBG.Engine.Tests.Runtime
{
    public class EcsIntegrationTests
    {
        private struct Value
        {
            public int Number;
        }

        private delegate void TickAction(ReadOnlyWorld world, CommandWriter writer, DeferredEntityResolver resolver);

        private sealed class System(TickAction action) : ITickSystem
        {
            public void Tick(ReadOnlyWorld world, WorldAccess access, in TickContext ctx,
                CommandWriter commands, DeferredEntityResolver resolver) => action(world, commands, resolver);
        }

        private sealed class FailingFrame : IFrameSystem
        {
            public bool Fail = true;
            public int Calls;
            public void Frame(ReadOnlyWorld world, in ClockSnapshot clock)
            {
                Calls++;

                if (Fail) throw new ArithmeticException();
            }
        }

        [Fact]
        public void FrameFailureReleasesHostAndSchedulerPhases()
        {
            World world = new();
            SequentialScheduler scheduler = new();

            FailingFrame frame = new();
            scheduler.AddFrameSystem(frame);

            SimulationHost host = new(world, new(), TickRate.Default, new ManualTimeSource(), scheduler);
            Assert.Throws<ArithmeticException>(host.Update);

            world.Create();
            frame.Fail = false;

            host.Update();
            Assert.Equal(2, frame.Calls);
        }

        [Fact]
        public void SchedulerResultsAreWorldLocalAndSurviveFramesWithoutTicks()
        {
            World first = new();
            World second = new();
            SequentialScheduler scheduler = new();

            DeferredEntity ticket = default;
            int calls = 0;

            scheduler.AddTickSystem(new System((view, writer, resolver) =>
            {
                calls++;
                if (calls == 1) ticket = writer.CreateEntity();
                else if (calls == 2) Assert.False(resolver.TryResolve(ticket, out _));
                else
                {
                    Assert.True(resolver.TryResolve(ticket, out var entity));
                    Assert.True(view.IsAlive(entity));
                }
            }));

            scheduler.RunTick(first, default);

            scheduler.RunFrame(first, default);
            scheduler.RunFrame(first, default);

            scheduler.RunTick(second, default);
            scheduler.RunTick(first, default);

            Assert.Equal(1, first.EntityCount);
            Assert.Equal(0, second.EntityCount);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ResultsAreSharedForExactlyTheNextTick(bool singleUpdate)
        {
            World world = new();
            SequentialScheduler scheduler = new();

            DeferredEntity ticket = default;
            DeferredEntityResolver retained = default;
            EntityHandle created = default;

            int tick = 0;
            CommandBuffer foreign = new(world);
            var foreignTicket = foreign.CreateEntity();
            foreign.Playback();

            scheduler.AddTickSystem(new System((view, writer, resolver) =>
            {
                tick++;
                if (tick == 1)
                {
                    ticket = writer.CreateEntity();
                    writer.Add(ticket, new Value { Number = 42 });
                }
                else if (tick == 2)
                {
                    writer.CreateEntity();

                    Assert.True(resolver.TryResolve(ticket, out created));
                    Assert.True(view.IsAlive(created));
                    Assert.Equal(42, view.Get<Value>(created).Number);

                    retained = resolver;
                }
                else Assert.False(resolver.TryResolve(ticket, out _));

                Assert.False(resolver.TryResolve(foreignTicket, out _));
                Assert.False(resolver.TryResolve(default, out _));
            }));

            scheduler.AddTickSystem(new System((view, writer, resolver) =>
            {
                Assert.Null(typeof(CommandWriter).GetMethod("Clear"));
                Assert.Null(typeof(CommandWriter).GetMethod("Playback"));

                Assert.Empty(typeof(CommandWriter).GetFields());
                Assert.Empty(typeof(CommandWriter).GetProperties());

                if (tick == 2)
                {
                    Assert.True(resolver.TryResolve(ticket, out var same));
                    Assert.Equal(created, same);
                }
            }));

            ManualTimeSource source = new();
            SimulationHost host = new(world, new(), TickRate.Default, source, scheduler);
            for (int i = 0; i < (singleUpdate ? 1 : 3); i++)
            {
                source.Advance(TimeSpan.FromMilliseconds(singleUpdate ? 60 : 20));
                host.Update();
            }

            Assert.Equal(3, tick);

            Assert.True(world.IsAlive(created));
            Assert.False(retained.TryResolve(ticket, out _));
        }

        [Fact]
        public void ExternalQueryRejectsUpdateBeforeClockChanges()
        {
            World world = new();
            var query = world.CreateQueryBuilder().Build();
            SequentialScheduler scheduler = new();

            int ticks = 0;
            scheduler.AddTickSystem(new System((_, _, _) => ticks++));

            ManualTimeSource source = new();
            SimulationHost host = new(world, new(), TickRate.Default, source, scheduler);

            source.Advance(TimeSpan.FromMilliseconds(10));
            host.Update();

            var before = host.Clock.Current;
            var iteration = world.ReadOnly.Query(query).GetEnumerator();

            source.Advance(TimeSpan.FromMilliseconds(30));
            try
            {
                Assert.Throws<InvalidOperationException>(host.Update);

                Assert.Equal(before.Tick, host.Clock.Current.Tick);
                Assert.Equal(before.Alpha, host.Clock.Current.Alpha);
            }
            finally { iteration.Dispose(); }

            host.Update();
            Assert.Equal(2, ticks);
            Assert.Equal(2UL, host.Clock.Current.Tick);
        }

        [Fact]
        public void PlaybackFailureDiscardsOtherBuffersAndHostCanResume()
        {
            World world = new();
            SequentialScheduler scheduler = new();

            bool fail = true;
            DeferredEntity ticket = default;

            scheduler.AddTickSystem(new System((view, writer, resolver) =>
            {
                if (!fail)
                {
                    Assert.True(resolver.TryResolve(ticket, out var entity));
                    Assert.True(view.IsAlive(entity));
                    return;
                }

                ticket = writer.CreateEntity();
                writer.Add(ticket, new Value());
                writer.Add(ticket, new Value());
            }));

            scheduler.AddTickSystem(new System((_, writer, _) => { if (fail) writer.CreateEntity(); }));

            ManualTimeSource source = new();
            SimulationHost host = new(world, new(), TickRate.Default, source, scheduler);
            source.Advance(TimeSpan.FromMilliseconds(40));

            var error = Assert.Throws<InvalidOperationException>(host.Update);
            Assert.Contains("index=2", error.Message);
            Assert.Contains("operation=Add", error.Message);
            Assert.Contains("DeferredEntity", error.Message);
            Assert.Contains("ComponentTypeId=", error.Message);

            Assert.NotNull(error.InnerException);
            Assert.Equal(1, world.EntityCount);

            fail = false;
            host.Update();
            Assert.Equal(2UL, host.Clock.Current.Tick);
            Assert.Equal(1, world.EntityCount);
        }

        [Fact]
        public void DirectSchedulerOwnsPhasesAndPlaybackOrder()
        {
            World world = new();
            var entity = world.Create();
            SequentialScheduler scheduler = new();

            scheduler.AddTickSystem(new System((_, writer, _) =>
            {
                Assert.Throws<InvalidOperationException>(() => world.Create());
                Assert.Throws<InvalidOperationException>(() => scheduler.RunTick(world, default));
                writer.Add(entity, new Value { Number = 1 });
            }));

            scheduler.AddTickSystem(new System((_, writer, _) =>
            {
                writer.Remove<Value>(entity);
                writer.Add(entity, new Value { Number = 2 });
            }));

            scheduler.RunTick(world, default);

            Assert.Equal(2, world.Get<Value>(entity).Number);
            world.Create();
        }
    }
}
