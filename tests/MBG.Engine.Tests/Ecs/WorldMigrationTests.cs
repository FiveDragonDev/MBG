using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Archetypes;
using MBG.Engine.Ecs.Components;
using MBG.Engine.Ecs.Entities;
using Xunit;

namespace MBG.Engine.Tests.Ecs
{
    public class WorldMigrationTests
    {
        private struct Position
        {
            public long X;
            public long Y;
            public long Z;
        }
        private struct Velocity
        {
            public int Value;
        }
        private struct Health
        {
            public int Value;
        }

        private static EntityLocation Location(World world, EntityHandle entity)
        {
            Assert.True(world.TryGetLocation(entity, out var location));
            Assert.Equal(entity, location.Chunk!.Entities[location.Row]);
            return location;
        }

        [Fact]
        public void AddAndRemovePreserveCommonValuesAndReturnToEmpty()
        {
            World world = new(chunkCapacity: 2);
            var entity = world.CreateEntity();
            Assert.True(world.IsAlive(entity));
            Assert.Same(world.EmptyArchetype, Location(world, entity).Chunk!.Archetype);
            Assert.False(world.Has<Position>(entity));

            world.Add(entity, new Position { X = 10, Y = 20, Z = 30 });
            var positionArchetype = Location(world, entity).Chunk!.Archetype;
            world.Add(entity, new Velocity { Value = 40 });
            world.Add(entity, new Health { Value = 50 });
            Assert.True(world.Has<Position>(entity));
            Assert.True(world.Has<Velocity>(entity));
            Assert.True(world.Has<Health>(entity));
            Assert.Equal(20L, world.Get<Position>(entity).Y);
            Assert.Equal(30L, world.Get<Position>(entity).Z);
            world.Get<Position>(entity).X = 99;

            Assert.True(world.Remove<Velocity>(entity));
            Assert.False(world.Has<Velocity>(entity));
            Assert.Equal(99L, world.Get<Position>(entity).X);
            Assert.Equal(50, world.Get<Health>(entity).Value);
            Assert.True(world.Remove<Health>(entity));
            Assert.Same(positionArchetype, Location(world, entity).Chunk!.Archetype);
            Assert.True(world.Remove<Position>(entity));
            Assert.Same(world.EmptyArchetype, Location(world, entity).Chunk!.Archetype);
            Assert.Equal(1, world.EntityCount);
            Assert.True(world.IsAlive(entity));
            Assert.True(world.DestroyEntity(entity));
            Assert.False(world.IsAlive(entity));
        }

        [Fact]
        public void MigrationsFromFullChunksRepairSwapLocationsAndGrowDestination()
        {
            World world = new(chunkCapacity: 2);
            var first = world.CreateEntity();
            var second = world.CreateEntity();
            var source = Location(world, first).Chunk!;
            Assert.Equal(source.Capacity, source.Count);

            world.Add(first, new Position { X = 1 });
            Assert.Same(source, Location(world, second).Chunk);
            Assert.Equal(0, Location(world, second).Row);

            world.Add(second, new Position { X = 2 });
            var full = Location(world, first).Chunk!;
            Assert.Equal(full.Capacity, full.Count);

            world.Add(first, new Velocity { Value = 3 });
            Assert.Equal(0, Location(world, second).Row);
            Assert.Same(full, Location(world, second).Chunk);
            Assert.Equal(2L, world.Get<Position>(second).X);

            world.Add(second, new Velocity { Value = 4 });
            var third = world.CreateEntity();
            world.Add(third, new Position { X = 5 });
            world.Add(third, new Velocity { Value = 6 });
            Assert.NotSame(Location(world, first).Chunk, Location(world, third).Chunk);

            Assert.True(world.Remove<Velocity>(first));
            Assert.Equal(0, Location(world, second).Row);
            Assert.Equal(4, world.Get<Velocity>(second).Value);
            Assert.Equal(1L, world.Get<Position>(first).X);
            Assert.True(world.Remove<Velocity>(second));
            Assert.True(world.Remove<Velocity>(third));
            Assert.Equal(5L, world.Get<Position>(third).X);
            Assert.Equal(3, world.EntityCount);
        }

        [Fact]
        public void InvalidOperationsLeaveEntityAndStorageUnchanged()
        {
            World world = new();
            var entity = world.CreateEntity();
            world.Add(entity, new Position { X = 12 });
            var before = Location(world, entity);
            Assert.Throws<InvalidOperationException>(() => world.Add(entity, new Position { X = 100 }));
            Assert.Throws<InvalidOperationException>(() => world.Get<Velocity>(entity));

            Assert.False(world.Remove<Velocity>(entity));
            Assert.Equal(12L, world.Get<Position>(entity).X);

            Assert.Same(before.Chunk, Location(world, entity).Chunk);
            Assert.Equal(before.Row, Location(world, entity).Row);
            Assert.Equal(1, before.Chunk!.Count);

            Assert.True(world.DestroyEntity(entity));

            var reused = world.CreateEntity();
            world.Add(reused, new Position { X = 13 });
            Assert.Equal(entity.Id, reused.Id);
            Assert.Equal(entity.Gen + 1, reused.Gen);

            EntityHandle[] invalid = [default, entity, EntityHandle.FromIdGen(EntityHandle.MaxIdValue, 1)];
            foreach (var handle in invalid)
            {
                Assert.False(world.IsAlive(handle));
                Assert.False(world.Has<Position>(handle));
                Assert.False(world.Remove<Position>(handle));
                Assert.False(world.DestroyEntity(handle));
                Assert.Throws<InvalidOperationException>(() => world.Add(handle, new Velocity()));
                Assert.Throws<InvalidOperationException>(() => world.Get<Position>(handle));
            }

            Assert.Equal(13L, world.Get<Position>(reused).X);
            Assert.Equal(1, world.EntityCount);
        }

        [Fact]
        public void ReadAndRemoveDoNotRegisterTypesAndClearEmptiesAllStorage()
        {
            ComponentRegistry registry = new();
            Assert.False(registry.TryGetId<Position>(out int missing));
            Assert.Equal(0, missing);
            Assert.Equal(0, registry.Count);

            int registered = registry.GetId<Position>();
            Assert.True(registry.TryGetId<Position>(out int found));
            Assert.Equal(registered, found);

            World world = new(chunkCapacity: 1);
            var first = world.CreateEntity();
            Assert.False(world.Has<Health>(first));
            Assert.False(world.Remove<Health>(first));
            Assert.Throws<InvalidOperationException>(() => world.Get<Health>(first));
            Assert.Equal(1, world.RegisterComponent<Position>());

            world.Add(first, new Position { X = 1 });
            var oldChunk = Location(world, first).Chunk!;
            world.Add(first, new Velocity { Value = 2 });
            var currentChunk = Location(world, first).Chunk!;
            var second = world.CreateEntity();

            world.Clear();
            world.Clear();

            Assert.Equal(0, world.EntityCount);
            Assert.Equal(0, oldChunk.Count);
            Assert.Equal(0, currentChunk.Count);

            Assert.All(world.EmptyArchetype.Chunks, chunk => Assert.Equal(0, chunk.Count));

            Assert.False(world.IsAlive(first));
            Assert.False(world.IsAlive(second));

            var next = world.CreateEntity();
            Assert.NotEqual(first, next);
            Assert.NotEqual(second, next);
        }

        [Fact]
        public void RandomStructuralChangesMatchReferenceModel()
        {
            World world = new(0, 3);
            int positionId = world.RegisterComponent<Position>();
            int velocityId = world.RegisterComponent<Velocity>();

            Archetype[] archetypes = [world.EmptyArchetype,
                world.GetOrCreateArchetype([positionId]), world.GetOrCreateArchetype([velocityId]),
                world.GetOrCreateArchetype([positionId, velocityId])];

            Dictionary<EntityHandle, (long? Position, int? Velocity)> model = [];
            Random random = new(734);

            for (int step = 0; step < 2000; step++)
            {
                int operation = random.Next(6);
                if (model.Count == 0 || operation == 0)
                    model.Add(world.CreateEntity(), (null, null));
                else
                {
                    var entity = model.Keys.ElementAt(random.Next(model.Count));
                    var state = model[entity];

                    switch (operation)
                    {
                        case 1:
                            Assert.True(world.DestroyEntity(entity));
                            model.Remove(entity);
                            break;

                        case 2:
                            if (state.Position is null) world.Add(entity, new Position { X = step });
                            else world.Get<Position>(entity).X = step;
                            model[entity] = (step, state.Velocity);
                            break;

                        case 3:
                            if (state.Velocity is null) world.Add(entity, new Velocity { Value = step });
                            else world.Get<Velocity>(entity).Value = step;
                            model[entity] = (state.Position, step);
                            break;

                        case 4:
                            Assert.Equal(state.Position.HasValue, world.Remove<Position>(entity));
                            model[entity] = (null, state.Velocity);
                            break;

                        case 5:
                            Assert.Equal(state.Velocity.HasValue, world.Remove<Velocity>(entity));
                            model[entity] = (state.Position, null);
                            break;
                    }
                }

                HashSet<EntityHandle> seen = [];
                foreach (var archetype in archetypes)
                {
                    foreach (var chunk in archetype.Chunks)
                    {
                        for (int row = 0; row < chunk.Count; row++)
                        {
                            var entity = chunk.Entities[row];
                            Assert.True(seen.Add(entity));
                            Assert.True(model.ContainsKey(entity));
                            Assert.True(world.IsAlive(entity));

                            var location = Location(world, entity);
                            Assert.Same(chunk, location.Chunk);
                            Assert.Equal(row, location.Row);

                            var expected = model[entity];
                            Assert.Equal(expected.Position.HasValue, world.Has<Position>(entity));
                            Assert.Equal(expected.Velocity.HasValue, world.Has<Velocity>(entity));

                            if (expected.Position is long p) Assert.Equal(p, world.Get<Position>(entity).X);
                            if (expected.Velocity is int v) Assert.Equal(v, world.Get<Velocity>(entity).Value);
                        }
                    }
                }

                Assert.Equal(model.Count, world.EntityCount);
                Assert.True(seen.SetEquals(model.Keys));
            }
        }
    }
}
