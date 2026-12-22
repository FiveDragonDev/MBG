using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Access;
using MBG.Engine.Ecs.Commands;
using MBG.Engine.Ecs.Commands.Deferred;
using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Ecs.Queries.Iteration;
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

        private delegate void TickAction(SystemWorld world, CommandWriter writer, DeferredEntityResolver resolver);

        private sealed class System(TickAction action) : ITickSystem
        {
            public void Tick(in TickSystemContext context) => action(context.World, context.Commands, context.CreatedEntities);
        }

        private sealed class FailingFrame : IFrameSystem
        {
            public bool Fail = true;
            public int Calls;
            public void Frame(in FrameSystemContext context)
            {
                Calls++;

                if (Fail) throw new ArithmeticException();
            }
        }

        private sealed class ReadOnlyFrame(World owner, EntityHandle entity) : IFrameSystem
        {
            public int Calls;

            public void Frame(in FrameSystemContext context)
            {
                Calls++;
                ReadOnlyWorld view = context.World;
                Assert.Equal(2, view.EntityCount);
                Assert.True(view.IsAlive(entity));
                Assert.True(view.Has<Value>(entity));
                ref readonly Value value = ref view.Read<Value>(entity);
                Assert.Equal(7, value.Number);

                ReadOnlyQueryEnumerable rows = view.Query<Value>();
                int sum = 0;
                foreach (var chunk in rows)
                {
                    ReadOnlySpan<Value> values = chunk.Read<Value>();
                    foreach (ref readonly var item in values) sum += item.Number;
                }
                Assert.Equal(18, sum);

                // The query is disposed: the system phase itself must still protect the owner.
                Assert.Throws<InvalidOperationException>(() => owner.Create());
                Assert.Throws<InvalidOperationException>(() => owner.Destroy(entity));
                Assert.Throws<InvalidOperationException>(() => owner.Remove<Value>(entity));
                Assert.Throws<InvalidOperationException>(() => new CommandBuffer(owner).Playback());
            }
        }

        [Fact]
        public void FrameReadsPostPlaybackStateAndKeepsOwnerStructurallyGuarded()
        {
            World world = new();
            var entity = world.Create();
            world.Add(entity, new Value { Number = 1 });
            SequentialScheduler scheduler = new();
            scheduler.AddTickSystem(new System((view, writer, _) =>
            {
                foreach (var chunk in view.Query<Value>()) chunk.Write<Value>()[0].Number = 7;
                var ticket = writer.Create();
                writer.Add(ticket, new Value { Number = 11 });
            }));
            scheduler.AddTickSystem(new System((view, _, _) =>
            {
                Assert.Equal(1, view.EntityCount);
                Assert.Equal(7, view.Read<Value>(entity).Number);
            }));
            ReadOnlyFrame frame = new(world, entity);
            scheduler.AddFrameSystem(frame);

            ManualTimeSource source = new();
            using SimulationHost host = new(world, new(), TickRate.Default, source, scheduler);
            source.Advance(TimeSpan.FromMilliseconds(20));
            host.Update();
            host.Update();
            Assert.Equal(2, frame.Calls);
            Assert.True(world.Destroy(entity));

            Assert.Equal(typeof(ReadOnlyWorld), typeof(FrameSystemContext).GetProperty("World")!.PropertyType);
            Assert.Null(typeof(FrameSystemContext).GetProperty("Commands"));
            Assert.Equal(typeof(ReadOnlyQueryEnumerable), typeof(ReadOnlyWorld).GetMethod("Query", [typeof(QueryDescription)])!.ReturnType);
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
        public void SessionResultsSurviveFramesWithoutTicks()
        {
            World first = new();
            SequentialScheduler scheduler = new();

            DeferredEntity ticket = default;
            int calls = 0;

            scheduler.AddTickSystem(new System((view, writer, resolver) =>
            {
                calls++;
                if (calls == 1) ticket = writer.Create();
                else
                {
                    Assert.True(resolver.TryResolve(ticket, out var entity));
                    Assert.True(view.IsAlive(entity));
                }
            }));

            ManualTimeSource source = new();
            using SimulationHost host = new(first, new(), TickRate.Default, source, scheduler);
            source.Advance(TimeSpan.FromMilliseconds(20));
            host.Update();
            host.Update();
            host.Update();
            source.Advance(TimeSpan.FromMilliseconds(20));
            host.Update();

            Assert.Equal(1, first.EntityCount);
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
            var foreignTicket = foreign.Create();
            foreign.Playback();

            scheduler.AddTickSystem(new System((view, writer, resolver) =>
            {
                tick++;
                if (tick == 1)
                {
                    ticket = writer.Create();
                    writer.Add(ticket, new Value { Number = 42 });
                }
                else if (tick == 2)
                {
                    writer.Create();

                    Assert.True(resolver.TryResolve(ticket, out created));
                    Assert.True(view.IsAlive(created));
                    Assert.Equal(42, view.Read<Value>(created).Number);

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
            var query = QueryDescription.Create().Build();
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

                ticket = writer.Create();
                writer.Add(ticket, new Value());
                writer.Add(ticket, new Value());
            }));

            scheduler.AddTickSystem(new System((_, writer, _) => { if (fail) writer.Create(); }));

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
        public void SessionOwnsPhasesAndPlaybackOrder()
        {
            World world = new();
            var entity = world.Create();
            SequentialScheduler scheduler = new();

            ManualTimeSource source = new();
            using SimulationHost host = new(world, new(), TickRate.Default, source, scheduler);

            scheduler.AddTickSystem(new System((_, writer, _) =>
            {
                Assert.Throws<InvalidOperationException>(() => world.Create());
                Assert.Throws<InvalidOperationException>(host.Update);
                writer.Add(entity, new Value { Number = 1 });
            }));

            scheduler.AddTickSystem(new System((_, writer, _) =>
            {
                writer.Remove<Value>(entity);
                writer.Add(entity, new Value { Number = 2 });
            }));

            source.Advance(TimeSpan.FromMilliseconds(20));
            host.Update();

            Assert.Equal(2, world.Read<Value>(entity).Number);
            world.Create();
        }
    }
}
