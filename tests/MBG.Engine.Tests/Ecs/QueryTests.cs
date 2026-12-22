using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Access;
using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Ecs.Queries.Chunks;
using Xunit;

namespace MBG.Engine.Tests.Ecs
{
    public class QueryTests
    {
        private struct Position
        {
            public int X;
        }
        private struct Velocity
        {
            public int X;
        }
        private struct Frozen { }

        private static World CreateWorld()
        {
            World world = new(chunkCapacity: 2);

            return world;
        }

        private static HashSet<EntityHandle> Collect(ReadOnlyWorld world, QueryDescription query)
        {
            HashSet<EntityHandle> result = [];
            foreach (var chunk in world.Query(query))
                foreach (var entity in chunk.Entities) Assert.True(result.Add(entity));
            return result;
        }

        [Fact]
        public void AllAndNoneMatchArchetypesAndMultipleChunks()
        {
            var world = CreateWorld();

            var all = QueryDescription.Create().WithAll<Position>().Build();
            var moving = QueryDescription.Create().WithAll<Position>().WithAll<Velocity>().Without<Frozen>().Build();
            var none = QueryDescription.Create().Without<Position>().Build();

            HashSet<EntityHandle> positions = [];
            HashSet<EntityHandle> expectedMoving = [];

            for (int i = 0; i < 6; i++)
            {
                var entity = world.CreateEntity();

                world.Add(entity, new Position { X = i });
                positions.Add(entity);

                if (i < 4)
                {
                    world.Add(entity, new Velocity { X = 1 });
                    expectedMoving.Add(entity);
                }
            }

            var frozen = world.CreateEntity();
            world.Add(frozen, new Position());
            world.Add(frozen, new Velocity());
            world.Add(frozen, new Frozen());
            positions.Add(frozen);

            var empty = world.CreateEntity();

            Assert.True(positions.SetEquals(Collect(world.ReadOnly, all)));
            Assert.True(expectedMoving.SetEquals(Collect(world.ReadOnly, moving)));
            Assert.Equal(new[] { empty }, Collect(world.ReadOnly, none));

            int chunks = 0;
            foreach (var chunk in world.ReadOnly.Query(moving))
            {
                chunks++;

                Assert.Equal(2, chunk.Count);
                Assert.Equal(chunk.Count, chunk.Read<Position>().Length);
                Assert.Equal(chunk.Count, chunk.Entities.Length);

                Assert.True(chunk.Has<Velocity>());
                Assert.False(chunk.Has<Frozen>());
            }

            Assert.Equal(2, chunks);
        }

        [Fact]
        public void EmptyQueryMatchesAllAndContradictionFailsBuild()
        {
            var world = CreateWorld();
            var everything = QueryDescription.Create().Build();
            Assert.Empty(Collect(world.ReadOnly, everything));

            var empty = world.CreateEntity();
            Assert.Equal(new[] { empty }, Collect(world.ReadOnly, everything));

            var missing = QueryDescription.Create().WithAll<Position>().Build();
            Assert.Empty(Collect(world.ReadOnly, missing));

            world.Add(empty, new Position());
            var builder = QueryDescription.Create().WithAll<Position>().Without<Position>();
            var error = Assert.Throws<InvalidOperationException>(() => builder.Build());
            Assert.Contains(nameof(Position), error.Message);
            Assert.Contains("WithAll", error.Message);
            Assert.Contains("Without", error.Message);
        }

        [Fact]
        public void PreparedQuerySeesNewArchetypesChunksAndMigrations()
        {
            var world = CreateWorld();
            var builder = QueryDescription.Create().WithAll<Position>();
            var query = builder.Build();

            builder.Without<Velocity>(); // Must not mutate query.
            Assert.Empty(Collect(world.ReadOnly, query));

            var first = world.CreateEntity();
            world.Add(first, new Position { X = 10 });
            Assert.Contains(first, Collect(world.ReadOnly, query));

            world.Add(first, new Velocity { X = 20 });
            Assert.Contains(first, Collect(world.ReadOnly, query));

            for (int i = 0; i < 5; i++)
            {
                var entity = world.CreateEntity();
                world.Add(entity, new Position());
            }

            Assert.Equal(6, Collect(world.ReadOnly, query).Count);

            world.Remove<Position>(first);
            Assert.DoesNotContain(first, Collect(world.ReadOnly, query));

            world.Add(first, new Position { X = 30 });
            Assert.Equal(6, Collect(world.ReadOnly, query).Count);

            world.DestroyEntity(first);
            Assert.Equal(5, Collect(world.ReadOnly, query).Count);

            world.Clear();
            Assert.Empty(Collect(world.ReadOnly, query));
        }

        [Fact]
        public void AccessWritesAndReadOnlyViewReflectsLiveState()
        {
            var world = CreateWorld();
            var entity = world.CreateEntity();

            world.Add(entity, new Position { X = 10 });
            world.Add(entity, new Velocity { X = 3 });

            var read = world.ReadOnly;
            var access = world.Access;
            ref readonly var position = ref read.Read<Position>(entity);
            ref readonly var systemPosition = ref access.Read<Position>(entity);
            access.Write<Position>(entity).X = 12;

            Assert.Equal(12, position.X);
            Assert.Equal(12, systemPosition.X);
            Assert.Equal(1, access.EntityCount);
            Assert.True(access.IsAlive(entity));
            Assert.True(access.Has<Position>(entity));
            Assert.True(read.IsAlive(entity));
            Assert.True(read.Has<Position>(entity));

            var query = QueryDescription.Create().WithAll<Position>().WithAll<Velocity>().Build();
            foreach (var chunk in access.Query(query))
            {
                var positions = chunk.Write<Position>();
                var velocities = chunk.Read<Velocity>();
                for (int i = 0; i < chunk.Count; i++) positions[i].X += velocities[i].X * 2;
            }

            Assert.Equal(18, read.Read<Position>(entity).X);
            Assert.Equal(18, systemPosition.X);
            Assert.Throws<InvalidOperationException>(() => access.Write<Frozen>(entity));
            Assert.Throws<InvalidOperationException>(() => access.Read<Frozen>(entity));

            world.DestroyEntity(entity);
            Assert.Throws<InvalidOperationException>(() => access.Write<Position>(entity));
            Assert.Throws<InvalidOperationException>(() => access.Read<Position>(entity));
            Assert.Throws<InvalidOperationException>(() => read.Read<Position>(entity));
        }

        [Fact]
        public void PublicFacadesDoNotExposeStructuralOperationsOrMutableStorage()
        {
            foreach (var type in new[] { typeof(ReadOnlyWorld), typeof(SystemWorld) })
            {
                Assert.Empty(type.GetFields());
                Assert.Empty(type.GetConstructors());

                foreach (string forbidden in new[] { "Create", "CreateEntity", "Destroy", "DestroyEntity", "Add", "Remove", "Clear", "GetRef", "TryGetLocation", "Playback", "op_Implicit" })
                    Assert.DoesNotContain(type.GetMethods(), method => method.Name == forbidden);

                Assert.DoesNotContain(type.GetProperties(), property => property.PropertyType == typeof(World));
            }

            var readReturn = typeof(ReadOnlyWorld).GetMethod("Read")!.ReturnParameter;

            Assert.True(readReturn.ParameterType.IsByRef);
            Assert.NotEmpty(readReturn.GetRequiredCustomModifiers());
            Assert.NotEmpty(typeof(SystemWorld).GetMethod("Read")!.ReturnParameter.GetRequiredCustomModifiers());
            Assert.Empty(typeof(SystemWorld).GetMethod("Write")!.ReturnParameter.GetRequiredCustomModifiers());
            Assert.Null(typeof(ReadOnlyWorld).GetMethod("Write"));
            Assert.Null(typeof(ReadOnlyQueryChunk).GetMethod("Write"));

            Assert.Equal(typeof(ReadOnlySpan<>), typeof(ReadOnlyQueryChunk).GetMethod("Read")!.ReturnType.GetGenericTypeDefinition());
            Assert.Equal(typeof(ReadOnlySpan<>), typeof(WritableQueryChunk).GetMethod("Read")!.ReturnType.GetGenericTypeDefinition());
            Assert.Equal(typeof(Span<>), typeof(WritableQueryChunk).GetMethod("Write")!.ReturnType.GetGenericTypeDefinition());
            Assert.Equal(typeof(ReadOnlySpan<EntityHandle>), typeof(WritableQueryChunk).GetProperty("Entities")!.PropertyType);
        }

        [Fact]
        public void StructuralChangesAreBlockedAndBreakAndExceptionReleaseIteration()
        {
            var world = CreateWorld();
            var entity = world.CreateEntity();
            var query = QueryDescription.Create().Build();

            foreach (var chunk in world.ReadOnly.Query(query))
            {
                Assert.Throws<InvalidOperationException>(() => world.CreateEntity());
                Assert.Throws<InvalidOperationException>(() => world.DestroyEntity(entity));
                Assert.Throws<InvalidOperationException>(() => world.Add(entity, new Position()));
                Assert.Throws<InvalidOperationException>(() => world.Remove<Position>(entity));
                Assert.Throws<InvalidOperationException>(() => world.Clear());
                Assert.Throws<InvalidOperationException>(() => world.RegisterComponent<long>());
                Assert.Throws<InvalidOperationException>(() => world.GetOrCreateArchetype([]));
                Assert.Equal(1, chunk.Count);
                break;
            }

            world.Add(entity, new Position());
            Assert.Throws<ArithmeticException>(() =>
            {
                foreach (var chunk in world.Access.Query(query)) throw new ArithmeticException();
            });

            Assert.True(world.Remove<Position>(entity));
            Assert.True(world.DestroyEntity(entity));
        }

        [Fact]
        public void NestedAndCopiedEnumeratorsCannotReleaseOtherLeases()
        {
            var world = CreateWorld();
            world.CreateEntity();

            var query = QueryDescription.Create().Build();
            var first = world.ReadOnly.Query(query).GetEnumerator();

            Assert.True(first.MoveNext());

            var view = first.Current;
            var copy = first;
            var second = world.Access.Query(query).GetEnumerator();
            Assert.True(second.MoveNext());

            copy.Dispose();
            first.Dispose();
            
            Assert.Throws<InvalidOperationException>(() => world.Clear());
            bool expired = false;
            
            try { _ = view.Count; }
            catch (InvalidOperationException) { expired = true; }
            
            Assert.True(expired);
            
            second.Dispose();
            world.Clear();
        }

        [Fact]
        public void LateRequiredAndExcludedTypesRefreshRetainedEnumerable()
        {
            var description = QueryDescription.Create().WithAll<Position>().Without<Frozen>().Build();
            World world = new();
            var rows = world.ReadOnly.Query(description);
            var entity = world.Create();
            Assert.Empty(Collect(world.ReadOnly, description));
            // Querying must not register either filter type.
            Assert.Equal(1, world.RegisterComponent<Velocity>());
            world.Add(entity, new Position());
            int count = 0;
            foreach (var chunk in rows) count += chunk.Count;
            Assert.Equal(1, count);
            world.RegisterComponent<Frozen>();
            Assert.Contains(entity, Collect(world.ReadOnly, description));
            world.Add(entity, new Frozen());
            foreach (var chunk in rows) Assert.Fail("Excluded component must remove the match.");
            world.Remove<Frozen>(entity);
            Assert.Contains(entity, Collect(world.ReadOnly, description));
        }

        [Fact]
        public void UnregisteredExcludedTypeDoesNotExcludeAnything()
        {
            World world = new();
            var description = QueryDescription.Create().Without<Frozen>().Build();
            var entity = world.Create();
            Assert.Contains(entity, Collect(world.ReadOnly, description));
            world.Add(entity, new Frozen());
            Assert.Empty(Collect(world.ReadOnly, description));
            var other = world.Create();
            Assert.Equal(new[] { other }, Collect(world.ReadOnly, description));
        }

        [Fact]
        public void DescriptionWorksAcrossDifferentRegistryOrders()
        {
            var description = QueryDescription.Create().WithAll<Position>().Without<Frozen>().Build();
            World first = new(), second = new();
            first.RegisterComponent<Position>();
            first.RegisterComponent<Frozen>();
            second.RegisterComponent<Frozen>();
            second.RegisterComponent<Position>();
            foreach (var world in new[] { first, second })
            {
                var match = world.Create();
                world.Add(match, new Position());
                var excluded = world.Create();
                world.Add(excluded, new Frozen());
                Assert.Equal(new[] { match }, Collect(world.ReadOnly, description));
                world.Add(excluded, new Position());
                Assert.Equal(new[] { match }, Collect(world.ReadOnly, description));
            }
            Assert.NotSame(first.GetQuery(description), second.GetQuery(description));
        }

        [Fact]
        public void SnapshotsAndEquivalentDescriptionsShareOnlyWorldLocalCache()
        {
            var builder = QueryDescription.Create().WithAll<Position>();
            var snapshot = builder.Build();
            builder.WithAll<Velocity>().Without<Frozen>();
            var changed = builder.Build();
            var equivalent = QueryDescription.Create().Without<Frozen>().Without<Frozen>()
                .WithAll<Velocity>().WithAll<Position>().WithAll<Position>().Build();
            Assert.NotEqual(snapshot, changed);
            Assert.Equal(changed, equivalent);
            Assert.Equal(changed.GetHashCode(), equivalent.GetHashCode());
            World world = new();
            Assert.Same(world.GetQuery(changed), world.GetQuery(equivalent));
            Assert.NotSame(world.GetQuery(snapshot), world.GetQuery(changed));
            Assert.Equal(snapshot, QueryDescription.Create().WithAll<Position>().Build());
            var entity = world.Create();
            world.Add(entity, new Position());
            Assert.Contains(entity, Collect(world.ReadOnly, snapshot));
            Assert.Empty(Collect(world.ReadOnly, changed));
        }

        [Fact]
        public void GenericQueriesShareCacheAndWarmTraversalDoesNotAllocate()
        {
            World world = new();
            var entity = world.Create();
            world.Add(entity, new Position());
            world.Add(entity, new Velocity());
            world.Add(entity, new Frozen());
            var one = QueryDescription.Create().WithAll<Position>().Build();
            var two = QueryDescription.Create().WithAll<Velocity>().WithAll<Position>().Build();
            var three = QueryDescription.Create().WithAll<Frozen>().WithAll<Velocity>().WithAll<Position>().Build();
            Assert.Same(world.GetQuery(one), world.GetQuery(RequiredQuery<Position>.Description));
            Assert.Same(world.GetQuery(two), world.GetQuery(RequiredQuery<Position, Velocity>.Description));
            Assert.Same(world.GetQuery(three), world.GetQuery(RequiredQuery<Position, Velocity, Frozen>.Description));
            int Traverse()
            {
                int count = 0;
                foreach (var chunk in world.Access.Query<Position>()) count += chunk.Count;
                foreach (var chunk in world.Access.Query<Position, Velocity>()) count += chunk.Count;
                foreach (var chunk in world.Access.Query<Position, Velocity, Frozen>()) count += chunk.Count;
                foreach (var chunk in world.ReadOnly.Query<Position>()) count += chunk.Count;
                foreach (var chunk in world.ReadOnly.Query<Position, Velocity>()) count += chunk.Count;
                foreach (var chunk in world.ReadOnly.Query<Position, Velocity, Frozen>()) count += chunk.Count;
                foreach (var chunk in world.ReadOnly.Query(two)) count += chunk.Count;
                return count;
            }
            for (int i = 0; i < 1000; i++) Traverse();
            long before = GC.GetAllocatedBytesForCurrentThread();
            int count = 0;
            for (int i = 0; i < 1000; i++) count += Traverse();
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(7000, count);
            Assert.Equal(0L, allocated);
        }

        [Fact]
        public void RepeatedWarmIterationDoesNotAllocate()
        {
            var world = CreateWorld();
            var query = QueryDescription.Create().Build();

            world.CreateEntity();
            for (int i = 0; i < 1000; i++)
                foreach (var chunk in world.ReadOnly.Query(query)) _ = chunk.Count;

            int count = 0;
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
                foreach (var chunk in world.ReadOnly.Query(query)) count += chunk.Count;
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.Equal(1000, count);
            Assert.Equal(0L, allocated);
        }
    }
}
