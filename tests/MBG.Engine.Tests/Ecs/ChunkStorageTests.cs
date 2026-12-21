using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Archetypes;
using MBG.Engine.Ecs.Components;
using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Storage;
using Xunit;

namespace MBG.Engine.Tests.Ecs
{
    public class ChunkStorageTests
    {
        private struct Position
        {
            public long X;
            public long Y;
            public long Z;
        }
        private struct Health
        {
            public int Value;
        }

        private static Archetype CreateArchetype()
        {
            ComponentRegistry components = new();

            int position = components.GetId<Position>();
            int health = components.GetId<Health>();

            return new ArchetypeRegistry(components).GetOrCreate([position, health]);
        }

        [Fact]
        public void AddFillsChunkAndRefWritesDoNotBoxOrMixColumns()
        {
            var archetype = CreateArchetype();
            Chunk chunk = new(archetype, 2);

            var first = EntityHandle.FromIdGen(10, 1);
            var second = EntityHandle.FromIdGen(20, 1);

            Assert.Equal(0, chunk.Add(first));
            Assert.Equal(1, chunk.Add(second));

            Assert.Equal(2, chunk.Count);
            Assert.Equal(2, chunk.Capacity);

            Assert.Same(archetype, chunk.Archetype);

            ref var position = ref chunk.GetRef<Position>(0);
            position = new Position { X = 10, Y = 20, Z = 30 };
            chunk.GetRef<Health>(0).Value = 40;

            Assert.Equal(20L, chunk.GetRef<Position>(0).Y);
            Assert.Equal(30L, chunk.GetRef<Position>(0).Z);

            Assert.Equal(40, chunk.GetRef<Health>(0).Value);

            Assert.Equal(0L, chunk.GetRef<Position>(1).X);

            Assert.Throws<InvalidOperationException>(() => chunk.Add(EntityHandle.FromIdGen(30, 1)));

            Assert.Equal([first, second], chunk.Entities.ToArray());

            Assert.Throws<ArgumentOutOfRangeException>(() => chunk.GetRef<Position>(2));
            Assert.Throws<ArgumentOutOfRangeException>(() => chunk.GetRef<Position>(-1));

            Assert.Throws<InvalidOperationException>(() => chunk.GetRef<byte>(0));

            for (int i = 0; i < 1000; i++) chunk.GetRef<Health>(0).Value++;

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) chunk.GetRef<Health>(0).Value++;
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.Equal(0L, allocated);
        }

        [Fact]
        public void SwapPopMovesEveryColumnAndClearsReusedTail()
        {
            Chunk chunk = new(CreateArchetype(), 3);

            for (uint i = 0; i < 3; i++)
            {
                int row = chunk.Add(EntityHandle.FromIdGen(i, 1));
                chunk.GetRef<Position>(row).X = 100 + i;
                chunk.GetRef<Health>(row).Value = 200 + (int)i;
            }

            var moved = chunk.Entities[2];

            Assert.Equal(moved, chunk.RemoveAt(1));
            Assert.Equal(2, chunk.Count);
            Assert.Equal(moved, chunk.Entities[1]);

            Assert.Equal(102L, chunk.GetRef<Position>(1).X);
            Assert.Equal(202, chunk.GetRef<Health>(1).Value);
            Assert.Equal(100L, chunk.GetRef<Position>(0).X);

            Assert.Equal(2, chunk.Add(EntityHandle.FromIdGen(50, 1)));

            Assert.Equal(0L, chunk.GetRef<Position>(2).X);
            Assert.Equal(0, chunk.GetRef<Health>(2).Value);

            Assert.Equal(EntityHandle.None, chunk.RemoveAt(2));
            Assert.Equal(EntityHandle.None, chunk.RemoveAt(1));
            Assert.Equal(EntityHandle.None, chunk.RemoveAt(0));

            Assert.Equal(0, chunk.Count);

            Assert.Throws<ArgumentOutOfRangeException>(() => chunk.RemoveAt(0));
            Assert.Throws<ArgumentException>(() => chunk.Add(default));

            Assert.Throws<ArgumentOutOfRangeException>(() => new Chunk(chunk.Archetype, 0));
        }

        [Fact]
        public void TypeErasedCopyFindsColumnsByIdAcrossDifferentArchetypes()
        {
            ComponentRegistry components = new();
            int health = components.GetId<Health>();
            int position = components.GetId<Position>();
            ArchetypeRegistry registry = new(components);

            Chunk source = new(registry.GetOrCreate([health, position]), 2);
            Chunk target = new(registry.GetOrCreate([position]), 2);

            source.Add(EntityHandle.FromIdGen(0, 1));
            target.Add(EntityHandle.FromIdGen(1, 1));

            source.GetRef<Position>(0) = new Position { X = 5, Y = 6, Z = 7 };
            source.CopyComponentTo(position, 0, target, 0);
            Assert.Equal(6L, target.GetRef<Position>(0).Y);
            Assert.Equal(7L, target.GetRef<Position>(0).Z);

            target.GetRef<Position>(0).X = 99;
            Assert.Equal(5L, source.GetRef<Position>(0).X);
            Assert.Throws<ArgumentException>(() => source.CopyComponentTo(health, 0, target, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => source.CopyComponentTo(position, 0, target, 1));

            Chunk foreign = new(CreateArchetype(), 2);
            foreign.Add(EntityHandle.FromIdGen(2, 1));
            Assert.Throws<ArgumentException>(() => source.CopyComponentTo(position, 0, foreign, 0));
        }

        [Fact]
        public void WorldUpdatesLocationsAndReusesIdsWithoutRevivingHandles()
        {
            World world = new(0, 3);

            int position = world.RegisterComponent<Position>();
            var archetype = world.GetOrCreateArchetype([position]);

            var first = world.Create(archetype);
            var middle = world.Create(archetype);
            var last = world.Create(archetype);
            var nextChunk = world.Create(archetype);

            world.GetRef<Position>(last).X = 77;
            Assert.Equal(2, archetype.Chunks.Count);
            Assert.True(world.TryGetLocation(middle, out var oldLocation));
            Assert.Equal(1, oldLocation.Row);

            Assert.True(world.Destroy(middle));
            Assert.False(world.IsAlive(middle));

            Assert.False(world.TryGetLocation(middle, out var deadLocation));
            Assert.False(deadLocation.IsValid);

            Assert.True(world.TryGetLocation(last, out var movedLocation));
            Assert.Same(oldLocation.Chunk, movedLocation.Chunk);
            Assert.Equal(1, movedLocation.Row);

            Assert.Equal(last, movedLocation.Chunk!.Entities[movedLocation.Row]);
            Assert.Equal(77L, world.GetRef<Position>(last).X);

            // The dense-list swap moves nextChunk, while the chunk swap moves last.
            Assert.True(world.TryGetLocation(nextChunk, out var otherLocation));
            Assert.Same(archetype.Chunks[1], otherLocation.Chunk);
            Assert.Equal(0, otherLocation.Row);

            var reused = world.Create(archetype);
            Assert.Equal(middle.Id, reused.Id);
            Assert.Equal(middle.Gen + 1, reused.Gen);
            Assert.Equal(0L, world.GetRef<Position>(reused).X);
            Assert.False(world.Destroy(middle));

            Assert.Throws<InvalidOperationException>(() => world.GetRef<Position>(middle));
            Assert.True(world.IsAlive(first));
            Assert.True(world.Destroy(reused));
            Assert.True(world.Destroy(nextChunk));

            world.Clear();
            world.Clear();
            Assert.Equal(0, world.EntityCount);

            Assert.All(archetype.Chunks, chunk => Assert.Equal(0, chunk.Count));
            Assert.False(world.IsAlive(first));
            Assert.False(world.IsAlive(last));
        }

        [Fact]
        public void EmptyEntitiesHaveLocationsAndForeignArchetypesAreRejected()
        {
            World world = new(chunkCapacity: 1);
            var entity = world.Create();

            Assert.True(world.TryGetLocation(entity, out var location));
            Assert.Same(world.EmptyArchetype, location.Chunk!.Archetype);
            Assert.Equal(entity, location.Chunk.Entities[location.Row]);
            Assert.False(world.TryGetLocation(default, out _));

            Assert.Throws<ArgumentException>(() => world.Create(new World().EmptyArchetype));
            Assert.Equal(1, world.EntityCount);
            Assert.True(world.Destroy(entity));
            Assert.Equal(0, location.Chunk.Count);
        }

        [Fact]
        public void ManagerValidatesLocationsAndClearsThemBeforeIdReuse()
        {
            EntityManager manager = new(0);
            Chunk chunk = new(CreateArchetype(), 2);

            var first = manager.Create();
            var second = manager.Create();
            Assert.False(manager.TryGetLocation(first, out _));

            manager.SetLocation(first, new(chunk, chunk.Add(first)));
            manager.SetLocation(second, new(chunk, chunk.Add(second)));
            Assert.Throws<ArgumentException>(() => manager.SetLocation(first, new(chunk, 1)));
            Assert.Throws<InvalidOperationException>(() => manager.Destroy(first));
            Assert.True(manager.IsAlive(first));

            var moved = chunk.RemoveAt(0);
            manager.SetLocation(moved, new(chunk, 0));
            manager.SetLocation(first, default);
            Assert.True(manager.Destroy(first));
            Assert.False(manager.TryGetLocation(first, out _));

            var reused = manager.Create();
            Assert.Equal(first.Id, reused.Id);
            Assert.Equal(first.Gen + 1, reused.Gen);
            Assert.False(manager.TryGetLocation(reused, out _));

            Assert.Throws<InvalidOperationException>(() => manager.SetLocation(first, default));
            Assert.True(manager.TryGetLocation(second, out var location));
            Assert.Equal(second, location.Chunk!.Entities[location.Row]);
        }

        [Fact]
        public void ColumnFactoriesUseIdenticalCapacityAndCopyWithoutBoxing()
        {
            var archetype = CreateArchetype();
            var positionInfo = archetype.ComponentTypes.Single(info => info.RuntimeType == typeof(Position));
            var healthInfo = archetype.ComponentTypes.Single(info => info.RuntimeType == typeof(Health));
            var source = Assert.IsType<ComponentColumn<Position>>(positionInfo.CreateColumn(4));
            var target = Assert.IsType<ComponentColumn<Position>>(positionInfo.CreateColumn(4));

            var health = healthInfo.CreateColumn(4);
            Assert.Equal(4, source.Capacity);
            Assert.Equal(source.Capacity, target.Capacity);
            Assert.Equal(source.Capacity, health.Capacity);

            source.GetRef(3) = new Position { X = 1, Y = 2, Z = 3 };

            for (int i = 0; i < 1000; i++) source.CopyTo(3, target, 0);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) source.CopyTo(3, target, 0);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.Equal(0L, allocated);
            Assert.Equal(3L, target.GetRef(0).Z);

            Assert.Throws<ArgumentException>(() => source.CopyTo(0, health, 0));
        }

        [Fact]
        public void RandomWorldLifetimesMaintainBidirectionalLocationsAcrossChunks()
        {
            World world = new(0, 7);
            int position = world.RegisterComponent<Position>();
            var populated = world.GetOrCreateArchetype([position]);

            Archetype[] archetypes = [world.EmptyArchetype, populated];
            Dictionary<EntityHandle, long?> live = [];
            Random random = new(42);

            for (int step = 0; step < 1000; step++)
            {
                if (live.Count == 0 || random.Next(2) == 0)
                {
                    bool hasPosition = random.Next(2) == 0;
                    var entity = world.Create(hasPosition ? populated : world.EmptyArchetype);
                    if (hasPosition) world.GetRef<Position>(entity).X = step;
                    live.Add(entity, hasPosition ? step : null);
                }
                else
                {
                    var entity = live.Keys.ElementAt(random.Next(live.Count));
                    Assert.True(world.Destroy(entity));
                    Assert.False(world.TryGetLocation(entity, out _));
                    live.Remove(entity);
                }

                HashSet<EntityHandle> seen = [];
                foreach (var archetype in archetypes)
                {
                    foreach (var chunk in archetype.Chunks)
                    {
                        for (int row = 0; row < chunk.Count; row++)
                        {
                            var entity = chunk.Entities[row];
                            Assert.True(entity.IsValid);
                            Assert.True(world.IsAlive(entity));
                            Assert.True(seen.Add(entity));
                            Assert.True(live.ContainsKey(entity));
                            Assert.True(world.TryGetLocation(entity, out var location));
                            Assert.Same(chunk, location.Chunk);
                            Assert.Equal(row, location.Row);
                            if (live[entity] is long value) Assert.Equal(value, world.GetRef<Position>(entity).X);
                        }
                    }
                }

                Assert.Equal(live.Count, world.EntityCount);
                Assert.True(seen.SetEquals(live.Keys));
            }
        }
    }
}
