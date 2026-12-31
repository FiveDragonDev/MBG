using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Archetypes;
using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Storage;
using Xunit;

namespace MBG.Engine.Tests.Ecs
{
    public class AvailableChunkTests
    {
        [Fact]
        public void FailedMigrationPreparationRestoresFullBoundaryAndPreservesSource()
        {
            World source = new(chunkCapacity: 1);
            var entity = source.Create(73);
            Assert.True(source.TryGetLocation(entity, out var original));
            World destination = new(chunkCapacity: 1);
            var archetype = destination.GetOrCreateArchetype([destination.RegisterComponent<int>()]);
            var target = archetype.GetOrCreateChunk(1);
            // Force CopyComponentTo to reject a foreign registry after target.Add has filled the chunk.
            var prepare = typeof(World).GetMethod("PrepareMigration",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                var error = Assert.Throws<System.Reflection.TargetInvocationException>(() =>
                    prepare.Invoke(null, [entity, original, target]));
                Assert.IsType<ArgumentException>(error.InnerException);
                Assert.Equal(0, target.Count);
                Assert.Same(target, archetype.GetOrCreateChunk(1));
                Assert.Equal(73, source.Read<int>(entity));
                Validate(source, original.Chunk!.Archetype);
                Validate(destination, archetype);
            }
            var created = destination.Create(19);
            Assert.True(destination.TryGetLocation(created, out var location));
            Assert.Same(target, location.Chunk);
            Assert.Equal(19, destination.Read<int>(created));
            Assert.Equal(-1, target.AvailableIndex);
        }

        [Fact]
        public void HolesMigrationsAndClearReuseEarliestChunksAndPreserveLocations()
        {
            World world = new(chunkCapacity: 2);
            var archetype = world.GetOrCreateArchetype([world.RegisterComponent<int>()]);
            var entities = Enumerable.Range(0, 20).Select(i => world.Create(i)).ToArray();
            foreach (int i in new[] { 14, 2, 18, 8, 0, 9 }) world.Add(entities[i], (long)i);
            Validate(world, archetype);
            // Holes in chunks 0,1,4,7,9 must be filled in creation order, including two in chunk 4.
            foreach (int index in new[] { 0, 1, 4, 4, 7, 9 })
            {
                var entity = world.Create(100 + index);
                Assert.True(world.TryGetLocation(entity, out var location));
                Assert.Same(archetype.Chunks[index], location.Chunk);
                Assert.Equal(100 + index, world.Read<int>(entity));
                Validate(world, archetype);
            }
            Assert.Equal(10, archetype.Chunks.Count);
            foreach (int i in new[] { 14, 2, 18, 8, 0, 9 })
            {
                Assert.Equal(i, world.Read<int>(entities[i]));
                Assert.Equal((long)i, world.Read<long>(entities[i]));
                world.Remove<long>(entities[i]);
                Assert.Equal(i, world.Read<int>(entities[i]));
                Validate(world, archetype);
            }
            for (int i = 0; i < entities.Length; i++) Assert.Equal(i, world.Read<int>(entities[i]));
            world.Clear();
            world.Clear();
            int chunks = archetype.Chunks.Count;
            for (int i = 0; i < chunks * 2; i++)
            {
                var entity = world.Create(i);
                Assert.True(world.TryGetLocation(entity, out var location));
                Assert.Same(archetype.Chunks[i / 2], location.Chunk);
                Validate(world, archetype);
            }
            Assert.Equal(chunks, archetype.Chunks.Count);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        public void PreparedRowRollbackRestoresAvailabilityWithoutDuplicateEntries(int capacity)
        {
            World world = new(chunkCapacity: capacity);
            var archetype = world.EmptyArchetype;
            for (int i = 0; i < capacity * 7; i++) world.Create();
            var target = archetype.Chunks[3];
            world.Destroy(target.Entities[0]);
            for (int attempt = 0; attempt < 20; attempt++)
            {
                Assert.Same(target, archetype.GetOrCreateChunk(capacity));
                // Same append/remove sequence used by failed creation and PrepareMigration.
                int row = target.Add(EntityHandle.FromIdGen(1000, 1));
                Assert.Equal(-1, target.AvailableIndex);
                target.RemoveAt(row);
                Validate(world, archetype);
            }
            world.Create();
            Assert.Equal(-1, target.AvailableIndex);
            world.Create();
            Assert.Equal(8, archetype.Chunks.Count);
            Validate(world, archetype);
        }

        private static void Validate(World world, Archetype archetype)
        {
            HashSet<int> positions = [];
            Chunk? firstAvailable = null;
            foreach (var chunk in archetype.Chunks)
            {
                if (chunk.Count < chunk.Capacity)
                {
                    firstAvailable ??= chunk;
                    Assert.True(chunk.AvailableIndex >= 0);
                    Assert.True(positions.Add(chunk.AvailableIndex));
                }
                else Assert.Equal(-1, chunk.AvailableIndex);
                for (int row = 0; row < chunk.Count; row++)
                {
                    Assert.True(world.TryGetLocation(chunk.Entities[row], out var location));
                    Assert.Same(chunk, location.Chunk);
                    Assert.Equal(row, location.Row);
                }
            }
            Assert.Equal(Enumerable.Range(0, positions.Count), positions.Order());
            if (firstAvailable is not null) Assert.Same(firstAvailable, archetype.GetOrCreateChunk(firstAvailable.Capacity));
        }
    }
}
