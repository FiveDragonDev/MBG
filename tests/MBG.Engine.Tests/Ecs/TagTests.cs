using System.Reflection;
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Archetypes;
using MBG.Engine.Ecs.Commands;
using MBG.Engine.Ecs.Components;
using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Ecs.Storage;
using Xunit;

namespace MBG.Engine.Tests.Ecs
{
    public class TagTests
    {
        private readonly struct Tag : ITag
        {
            public static int Value => 42;
        }
        private readonly struct OtherTag : ITag;
        private readonly struct InvalidTag(int value) : ITag
        {
            public int Value => _value;

            private readonly int _value = value;
        }
        private readonly struct PropertyTag : ITag
        {
            public int Value { get; init; }
        }
        private struct ByteComponent
        {
            public byte Value;
        }
        private struct Number
        {
            public long Value;
        }

        private static EntityLocation Location(World world, EntityHandle entity)
        {
            Assert.True(world.TryGetLocation(entity, out var location));
            Assert.Equal(entity, location.Chunk!.Entities[location.Row]);
            return location;
        }

        [Fact]
        public void RegistryValidatesFieldsBeforeAssigningIdsAndTagsHaveNoStorage()
        {
            ComponentRegistry registry = new();
            Assert.Throws<ArgumentException>(() => registry.GetId<InvalidTag>());
            Assert.Throws<ArgumentException>(() => registry.GetId<PropertyTag>());
            Assert.Equal(0, registry.Count);
            Assert.False(registry.TryGetId<InvalidTag>(out _));

            int tag = registry.GetId<Tag>();
            Assert.Equal(1, tag);
            Assert.Equal(tag, registry.GetId<Tag>());
            var info = registry.GetInfo(tag);
            Assert.True(info.IsTag);
            Assert.Equal(0, info.Size);
            Assert.Throws<InvalidOperationException>(() => info.CreateStorage(4));
            Assert.Throws<InvalidOperationException>(() => info.CreateColumn(4));

            int data = registry.GetId<ByteComponent>();
            Assert.False(registry.GetInfo(data).IsTag);
            Assert.Equal(1, registry.GetInfo(data).Size);
            Assert.IsType<ByteComponent[]>(registry.GetInfo(data).CreateStorage(4));

            ArchetypeRegistry archetypes = new(registry);
            Chunk mixed = new(archetypes.GetOrCreate([tag, data]), 4);
            Chunk tags = new(archetypes.GetOrCreate([tag]), 4);
            var columns = typeof(Chunk).GetField("_columns", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Assert.Single((ComponentColumn[])columns.GetValue(mixed)!);
            Assert.Empty((ComponentColumn[])columns.GetValue(tags)!);
            mixed.Add(EntityHandle.FromIdGen(0, 1));
            mixed.GetRef<ByteComponent>(0).Value = 9;
            Assert.Equal(9, mixed.GetRef<ByteComponent>(0).Value);
            Assert.True(mixed.Has<Tag>());
            Assert.True(tags.Has<Tag>());
        }

        [Fact]
        public void CreationSupportsMixedTagOnlyAndPreparedArchetypes()
        {
            World world = new();
            var mixed = world.Create(new Tag(), new Number { Value = 123 }, new OtherTag());
            var tags = world.Create(new Tag(), new OtherTag());
            var single = world.Create(new Tag());
            var prepared = world.Create(Location(world, mixed).Chunk!.Archetype);
            Assert.Equal(123, world.Read<Number>(mixed).Value);
            Assert.Equal(0, world.Read<Number>(prepared).Value);
            foreach (var entity in new[] { mixed, tags, single, prepared })
            {
                Assert.True(world.Has<Tag>(entity));
                Assert.True(Location(world, entity).Chunk!.Has<Tag>());
            }
            Assert.Throws<ArgumentException>(() => world.Create(new Tag(), new Tag()));
            Assert.Throws<ArgumentException>(() => world.Create(new Number(), new InvalidTag()));
            Assert.Equal(4, world.EntityCount);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void MigrationPreservesDataAndSwapLocationsForEveryTagIdPosition(int order)
        {
            World world = new(chunkCapacity: 2);
            if (order == 0) world.RegisterComponent<Tag>();
            world.RegisterComponent<Number>();
            if (order == 1) world.RegisterComponent<Tag>();
            world.RegisterComponent<ByteComponent>();
            if (order == 2) world.RegisterComponent<Tag>();
            var first = world.Create(new Number { Value = 11 }, new ByteComponent { Value = 12 });
            var second = world.Create(new Number { Value = 21 }, new ByteComponent { Value = 22 });
            world.AddTag<Tag>(first);
            Assert.Equal(0, Location(world, second).Row);
            world.AddTag<Tag>(second);
            world.AddTag<OtherTag>(first);
            Assert.Equal(0, Location(world, second).Row);
            Assert.True(world.Remove<Number>(first));
            world.Add(first, new Number { Value = 31 });
            Assert.True(world.RemoveTag<Tag>(first));
            Assert.True(world.Remove<Tag>(second));
            Assert.True(world.Remove<OtherTag>(first));
            Assert.Equal(31, world.Read<Number>(first).Value);
            Assert.Equal(12, world.Read<ByteComponent>(first).Value);
            Assert.Equal(21, world.Read<Number>(second).Value);
            Assert.Equal(22, world.Read<ByteComponent>(second).Value);
            Location(world, first);
            Location(world, second);
            Assert.False(world.Has<Tag>(first));
            Assert.False(Location(world, first).Chunk!.Has<Tag>());
        }

        [Fact]
        public void QueriesRefreshForNewTagTypesAndArchetypesAndAgreeWithWorldHas()
        {
            World world = new();
            var all = world.ReadOnly.Query(QueryDescription.Create().WithAll<Tag>().Build());
            var without = world.ReadOnly.Query(QueryDescription.Create().Without<Tag>().Build());
            var first = world.Create(new Number { Value = 5 });
            int count = 0;
            foreach (var chunk in all) count += chunk.Count;
            Assert.Equal(0, count);
            foreach (var chunk in without) count += chunk.Count;
            Assert.Equal(1, count);
            world.AddTag<Tag>(first);
            world.Create(new Tag(), new OtherTag());
            count = 0;
            foreach (var chunk in all)
            {
                Assert.True(chunk.Has<Tag>());
                foreach (var entity in chunk.Entities) Assert.True(world.Has<Tag>(entity));
                count += chunk.Count;
            }
            Assert.Equal(2, count);
            count = 0;
            foreach (var chunk in without) count += chunk.Count;
            Assert.Equal(0, count);
            world.RemoveTag<Tag>(first);
            foreach (var chunk in without)
            {
                Assert.False(chunk.Has<Tag>());
                count += chunk.Count;
            }
            Assert.Equal(1, count);
        }

        [Fact]
        public void ValueOperationsRejectTagsWithoutChangingWorldOrCompletedResults()
        {
            World world = new();
            var entity = world.Create(new Number { Value = 7 }, new Tag());
            var before = Location(world, entity);
            Assert.Throws<InvalidOperationException>(() => world.Read<Tag>(entity));
            Assert.Throws<InvalidOperationException>(() => world.Write<Tag>(entity));
            Assert.Throws<InvalidOperationException>(() => world.Set(entity, new Tag()));
            Assert.Contains("AddTag<T>()", Assert.Throws<InvalidOperationException>(() => world.Add(entity, new Tag())).Message);
            Assert.Throws<InvalidOperationException>(() => world.ReadOnly.Read<Tag>(entity));
            Assert.Throws<InvalidOperationException>(() => world.Access.Read<Tag>(entity));
            Assert.Throws<InvalidOperationException>(() => world.Access.Write<Tag>(entity));
            Assert.Throws<InvalidOperationException>(() => world.Access.Set(entity, new Tag()));
            Assert.Throws<InvalidOperationException>(() => ReadTagQuery(world));
            Assert.Throws<InvalidOperationException>(() => WriteTagQuery(world));
            Assert.Same(before.Chunk, Location(world, entity).Chunk);
            Assert.Equal(7, world.Read<Number>(entity).Value);

            CommandBuffer commands = new(world);
            var pending = commands.Create(new Tag());
            Assert.Throws<InvalidOperationException>(() => commands.Add(pending, new Tag()));
            Assert.Throws<InvalidOperationException>(() => commands.Set(pending, new Tag()));
            Assert.Throws<ArgumentException>(() => commands.AddTag<InvalidTag>(pending));
            Assert.Throws<ArgumentException>(() => commands.Create(new PropertyTag()));
            Assert.Throws<ArgumentException>(() => commands.Create(new Tag(), new Tag()));
            Assert.Equal(1, commands.Count);
            commands.Playback();
            var resolved = commands.Resolve(pending);
            Assert.Throws<InvalidOperationException>(() => commands.Writer.Add(entity, new Tag()));
            Assert.Throws<InvalidOperationException>(() => commands.Writer.Set(entity, new Tag()));
            Assert.Equal(0, commands.Count);
            Assert.Equal(resolved, commands.Resolve(pending));
        }

        private static void ReadTagQuery(World world)
        {
            foreach (var chunk in world.ReadOnly.Query<Tag>()) chunk.Read<Tag>();
        }

        private static void WriteTagQuery(World world)
        {
            foreach (var chunk in world.Access.Query<Tag>()) chunk.Write<Tag>();
        }

        [Fact]
        public void TagCommandsHaveNoPayloadAndApplyInOrderAfterIteration()
        {
            World world = new();
            var entity = world.Create(new Number { Value = 9 });
            CommandBuffer commands = new(world);
            foreach (var chunk in world.Access.Query<Number>())
            {
                Assert.Throws<InvalidOperationException>(() => world.AddTag<Tag>(entity));
                Assert.Throws<InvalidOperationException>(() => world.RemoveTag<Tag>(entity));
                commands.Writer.AddTag<Tag>(entity);
                commands.Writer.RemoveTag<Tag>(entity);
                commands.Writer.AddTag<OtherTag>(entity);
                Assert.Throws<InvalidOperationException>(() => commands.Playback());
                Assert.Equal(3, commands.Count);
            }
            var payloadLength = typeof(CommandBuffer).GetField("_payloadLength", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Assert.Equal(0, (int)payloadLength.GetValue(commands)!);
            var pending = commands.Writer.Create(new Number { Value = 17 }, new Tag());
            commands.Writer.RemoveTag<Tag>(pending);
            commands.Writer.AddTag<OtherTag>(pending);
            commands.Writer.AddTag<Tag>(pending);
            commands.Remove<Tag>(pending);
            commands.Playback();
            Assert.False(world.Has<Tag>(entity));
            Assert.True(world.Has<OtherTag>(entity));
            Assert.Equal(9, world.Read<Number>(entity).Value);
            var created = commands.Resolve(pending);
            Assert.False(world.Has<Tag>(created));
            Assert.True(world.Has<OtherTag>(created));
            Assert.Equal(17, world.Read<Number>(created).Value);
            Location(world, entity);
            Location(world, created);
        }

        [Fact]
        public void TagErrorsPreserveLocationsAndRemovalDoesNotRegisterUnknownTypes()
        {
            World world = new();
            var entity = world.Create();
            Assert.False(world.RemoveTag<Tag>(entity));
            Assert.False(world.RemoveTag<Tag>(default));
            Assert.Equal(1, world.RegisterComponent<Number>());
            Assert.Throws<InvalidOperationException>(() => world.AddTag<Tag>(default));
            Assert.Throws<ArgumentException>(() => world.AddTag<InvalidTag>(entity));
            world.AddTag<Tag>(entity);
            var before = Location(world, entity);
            Assert.Throws<InvalidOperationException>(() => world.AddTag<Tag>(entity));
            Assert.Same(before.Chunk, Location(world, entity).Chunk);

            CommandBuffer commands = new(world);
            commands.AddTag<Tag>(entity);
            commands.RemoveTag<Tag>(entity);
            var error = Assert.Throws<InvalidOperationException>(() => commands.Playback());
            Assert.Contains("operation=AddTag", error.Message);
            Assert.True(world.Has<Tag>(entity));
            Assert.Equal(0, commands.Count);
            world.Destroy(entity);
            Assert.False(world.RemoveTag<Tag>(entity));
        }
    }
}
