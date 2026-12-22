using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Ecs.Commands;
using MBG.Engine.Ecs.Commands.Deferred;
using MBG.Engine.Ecs.Entities;
using Xunit;

namespace MBG.Engine.Tests.Ecs
{
    public class CommandBufferTests
    {
        private struct Large
        {
            public long A, B, C, D;
        }
        private struct Small
        {
            public byte Value;
        }

        [Fact]
        public void ClearingAndReusingOneBufferDoesNotAffectAnother()
        {
            World world = new();
            CommandBuffer first = new(world);
            CommandBuffer second = new(world);

            var a = first.Writer.CreateEntity();
            first.Writer.Add(a, new Small { Value = 9 });

            var stale = second.Writer.CreateEntity();
            second.Clear();

            var b = second.Writer.CreateEntity();
            first.Playback();
            second.Playback();

            Assert.Equal(9, world.Get<Small>(first.Resolve(a)).Value);

            Assert.True(world.IsAlive(second.Resolve(b)));
            Assert.False(second.TryResolve(stale, out _));
            Assert.False(first.TryResolve(b, out _));

            second.Clear();
            Assert.True(first.TryResolve(a, out _));
        }

        [Fact]
        public void DeferredCreationCopiesArbitraryPayloadAndResolvesAfterPlayback()
        {
            World world = new();
            CommandBuffer commands = new(world);

            var deferred = commands.CreateEntity();
            Large value = new() { A = 10, B = 20, C = 30, D = 40 };

            commands.Add(deferred, new Small { Value = 7 });
            commands.Add(deferred, value);
            value.D = 99;

            Assert.False(commands.TryResolve(deferred, out _));
            Assert.Throws<InvalidOperationException>(() => commands.Resolve(deferred));
            Assert.Equal(0, world.EntityCount);

            commands.Playback();
            var entity = commands.Resolve(deferred);

            Assert.True(world.IsAlive(entity));
            Assert.Equal(10, world.Get<Large>(entity).A);
            Assert.Equal(20, world.Get<Large>(entity).B);
            Assert.Equal(30, world.Get<Large>(entity).C);
            Assert.Equal(40, world.Get<Large>(entity).D);
            Assert.Equal(7, world.Get<Small>(entity).Value);

            Assert.Equal(0, commands.Count);
            commands.Playback();
            Assert.Equal(entity, commands.Resolve(deferred));
            Assert.Equal(1, world.EntityCount);
        }

        [Fact]
        public void CommandsExecuteSequentiallyAndStaleDestroyDoesNotTouchReusedId()
        {
            World world = new();
            var original = world.CreateEntity();
            CommandBuffer commands = new(world);

            commands.Add(original, new Small { Value = 1 });
            commands.Remove<Small>(original);
            commands.Add(original, new Small { Value = 2 });
            commands.DestroyEntity(original);

            var replacement = commands.CreateEntity();
            commands.Add(replacement, new Small { Value = 3 });
            commands.DestroyEntity(original);
            commands.Remove<Small>(original);
            commands.Remove<Large>(replacement);

            commands.Playback();

            var entity = commands.Resolve(replacement);

            Assert.Equal(original.Id, entity.Id);
            Assert.Equal(original.Gen + 1, entity.Gen);
            Assert.False(world.IsAlive(original));
            Assert.Equal(3, world.Get<Small>(entity).Value);
            Assert.Equal(1, world.EntityCount);
        }

        [Fact]
        public void FailureKeepsAppliedPrefixDiscardsSuffixAndAllowsReuse()
        {
            World world = new();
            CommandBuffer commands = new(world);
            var created = commands.CreateEntity();

            commands.Add(created, new Small { Value = 1 });
            commands.Add(created, new Small { Value = 2 });

            var skipped = commands.CreateEntity();
            Assert.Throws<InvalidOperationException>(() => commands.Playback());

            var entity = commands.Resolve(created);
            Assert.False(commands.TryResolve(skipped, out _));
            Assert.Equal(1, world.Get<Small>(entity).Value);
            Assert.Equal(0, commands.Count);

            commands.Playback();
            Assert.Equal(1, world.EntityCount);

            commands.Remove<Small>(entity);
            Assert.False(commands.TryResolve(created, out _));

            commands.Playback();
            Assert.False(world.Has<Small>(entity));
        }

        [Fact]
        public void DeferredTicketsAreBatchLocalAndClearInvalidatesThem()
        {
            World world = new();
            CommandBuffer first = new(world);
            CommandBuffer second = new(world);
            var ticket = first.CreateEntity();

            Assert.Throws<ArgumentException>(() => first.Add(default(DeferredEntity), new Small()));
            Assert.Throws<ArgumentException>(() => second.DestroyEntity(ticket));
            Assert.Throws<ArgumentException>(() => second.Remove<Small>(ticket));

            first.Clear();
            Assert.Equal(0, first.Count);
            Assert.Throws<ArgumentException>(() => first.Add(ticket, new Small()));

            first.Playback();
            Assert.Equal(0, world.EntityCount);

            var next = first.CreateEntity();
            first.Playback();
            Assert.False(first.TryResolve(ticket, out _));
            Assert.True(first.TryResolve(next, out var entity));

            Assert.Throws<ArgumentException>(() => first.DestroyEntity(next));
            second.DestroyEntity(entity);
            second.Playback();
            Assert.False(world.IsAlive(entity));
            Assert.Equal(entity, first.Resolve(next));
        }

        [Fact]
        public void RecordingDuringQueryIsAllowedButPlaybackPreservesBatchUntilQueryEnds()
        {
            World world = new();
            world.CreateEntity();
            var query = QueryDescription.Create().Build();
            CommandBuffer commands = new(world);

            foreach (var chunk in world.ReadOnly.Query(query))
            {
                foreach (var entity in chunk.Entities) commands.Add(entity, new Large { D = 123 });

                Assert.Throws<InvalidOperationException>(() => commands.Playback());
                Assert.Equal(1, commands.Count);
            }

            commands.Playback();

            foreach (var chunk in world.ReadOnly.Query(query))
                Assert.Equal(123, chunk.Read<Large>()[0].D);
        }

        [Fact]
        public void DeadHandlesAndCreateThenDestroyHaveDefinedSemantics()
        {
            World world = new();
            CommandBuffer commands = new(world);

            commands.DestroyEntity(default(EntityHandle));
            commands.Remove<Small>(default(EntityHandle));
            commands.Playback();

            commands.Add(default(EntityHandle), new Small());
            Assert.Throws<InvalidOperationException>(() => commands.Playback());
            Assert.Equal(0, commands.Count);

            var ticket = commands.CreateEntity();
            commands.DestroyEntity(ticket);
            commands.DestroyEntity(ticket);
            commands.Playback();

            Assert.False(world.IsAlive(commands.Resolve(ticket)));
            Assert.Equal(0, world.EntityCount);
        }

        [Fact]
        public void WarmRecordingReusesStorageWithoutPerCommandAllocation()
        {
            World world = new();
            CommandBuffer commands = new(world);

            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < 1000; i++)
                {
                    var ticket = commands.CreateEntity();
                    commands.Add(ticket, new Large { D = i });
                }

                commands.Clear();
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
            {
                var ticket = commands.CreateEntity();
                commands.Add(ticket, new Large { D = i });
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(0, allocated);

            commands.Playback();
            Assert.Equal(1000, world.EntityCount);
        }

        [Fact]
        public void MultiChunkPlaybackMaintainsUniqueLocationsAndValues()
        {
            World world = new(chunkCapacity: 3);

            world.RegisterComponent<Small>();
            world.RegisterComponent<Large>();

            var query = QueryDescription.Create().Build();
            CommandBuffer commands = new(world);
            DeferredEntity[] tickets = new DeferredEntity[40];

            for (int i = 0; i < tickets.Length; i++)
            {
                tickets[i] = commands.CreateEntity();
                commands.Add(tickets[i], new Large { D = i });
                commands.Add(tickets[i], new Small { Value = (byte)i });

                if (i % 3 == 0) commands.Remove<Small>(tickets[i]);
                if (i % 4 == 0) commands.DestroyEntity(tickets[i]);
            }

            commands.Playback();
            HashSet<EntityHandle> seen = [];

            foreach (var chunk in world.ReadOnly.Query(query))
            {
                for (int row = 0; row < chunk.Count; row++)
                {
                    var entity = chunk.Entities[row];
                    Assert.True(seen.Add(entity));
                    Assert.True(world.IsAlive(entity));
                    Assert.True(world.TryGetLocation(entity, out var location));
                    Assert.Equal(entity, location.Chunk!.Entities[location.Row]);

                    int i = (int)chunk.Read<Large>()[row].D;
                    Assert.NotEqual(0, i % 4);
                    Assert.Equal(entity, commands.Resolve(tickets[i]));
                    Assert.Equal(i % 3 != 0, world.Has<Small>(entity));

                    if (i % 3 != 0) Assert.Equal((byte)i, world.Get<Small>(entity).Value);
                }
            }

            Assert.Equal(30, seen.Count);
            Assert.Equal(seen.Count, world.EntityCount);
        }
    }
}
