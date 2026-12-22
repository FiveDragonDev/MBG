using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Access;
using MBG.Engine.Ecs.Commands;
using MBG.Engine.Ecs.Commands.Deferred;
using MBG.Engine.Ecs.Entities;
using Xunit;

namespace MBG.Engine.Tests.Ecs
{
    public class CreationAndSetTests
    {
        private struct Position { public long X; }
        private struct Velocity { public int X; }
        private struct Health { public byte Value; }

        [Fact]
        public void TypedCreationUsesOnlyFinalArchetypeAndRegistersTypes()
        {
            World world = new(chunkCapacity: 1);
            var entity = world.Create(new Position { X = 10 }, new Velocity { X = 20 }, new Health { Value = 30 });
            Assert.True(world.TryGetLocation(entity, out var location));
            Assert.Equal(3, location.Chunk!.Archetype.ComponentIds.Length);
            Assert.Empty(world.EmptyArchetype.Chunks);
            int p = world.RegisterComponent<Position>();
            int v = world.RegisterComponent<Velocity>();
            int h = world.RegisterComponent<Health>();
            Assert.Same(world.GetOrCreateArchetype([h, v, p]), location.Chunk.Archetype);
            Assert.Empty(world.GetOrCreateArchetype([p]).Chunks);
            Assert.Empty(world.GetOrCreateArchetype([p, v]).Chunks);
            Assert.Equal(10, world.Read<Position>(entity).X);
            Assert.Equal(20, world.Read<Velocity>(entity).X);
            Assert.Equal(30, world.Read<Health>(entity).Value);

            var one = world.Create(new Health { Value = 7 });
            var two = world.Create(new Velocity { X = 8 }, new Position { X = 9 });
            Assert.Equal(7, world.Read<Health>(one).Value);
            Assert.Equal(8, world.Read<Velocity>(two).X);
            Assert.Equal(9, world.Read<Position>(two).X);
            Assert.Equal(3, world.EntityCount);
        }

        [Fact]
        public void CreationSnapshotsStorageReferencesAcrossChunkGrowthAndDeferredPlayback()
        {
            World world = new(chunkCapacity: 1);
            var source = world.Create(new Position { X = 17 }, new Velocity { X = 19 }, new Health { Value = 23 });
            var copy = world.Create(in world.Read<Position>(source), in world.Read<Velocity>(source), in world.Read<Health>(source));
            CommandBuffer buffer = new(world);
            var ticket = buffer.Writer.Create(in world.Read<Position>(source), in world.Read<Velocity>(source), in world.Read<Health>(source));
            world.Set(source, new Position { X = 99 });
            world.Destroy(source);
            buffer.Playback();
            foreach (var entity in new[] { copy, buffer.Resolve(ticket) })
            {
                Assert.Equal(17, world.Read<Position>(entity).X);
                Assert.Equal(19, world.Read<Velocity>(entity).X);
                Assert.Equal(23, world.Read<Health>(entity).Value);
            }
        }

        [Fact]
        public void DuplicateTypesFailBeforeRegistrationAndDoNotInvalidateResults()
        {
            World world = new();
            Assert.Throws<ArgumentException>(() => world.Create(new Position(), new Position()));
            Assert.Throws<ArgumentException>(() => world.Create(new Position(), new Position(), new Health()));
            Assert.Throws<ArgumentException>(() => world.Create(new Position(), new Health(), new Position()));
            Assert.Throws<ArgumentException>(() => world.Create(new Health(), new Position(), new Position()));
            Assert.Equal(0, world.EntityCount);
            Assert.Empty(world.EmptyArchetype.Chunks);
            Assert.Equal(1, world.RegisterComponent<Velocity>());

            CommandBuffer buffer = new(world);
            var ticket = buffer.Create(new Health { Value = 5 });
            Assert.Throws<ArgumentException>(() => buffer.Writer.Create(new Position(), new Position()));
            Assert.Equal(1, buffer.Count);
            buffer.Playback();
            var entity = buffer.Resolve(ticket);
            Assert.Throws<ArgumentException>(() => buffer.Create(new Position(), new Health(), new Position()));
            Assert.Equal(entity, buffer.Resolve(ticket));
            Assert.Equal(0, buffer.Count);
            buffer.Create(new Position());
            Assert.False(buffer.TryResolve(ticket, out _));
        }

        [Fact]
        public void SetIsNonStructuralStrictAndAvailableDuringQueries()
        {
            World world = new();
            var entity = world.Create(new Position { X = 1 });
            world.TryGetLocation(entity, out var before);
            foreach (var chunk in world.Access.Query<Position>())
            {
                world.Set(entity, new Position { X = 2 });
                world.Access.Set(entity, new Position { X = 3 });
                Assert.Equal(3, chunk.Read<Position>()[0].X);
                Assert.Throws<InvalidOperationException>(() => world.Create(new Velocity()));
            }
            world.TryGetLocation(entity, out var after);
            Assert.Same(before.Chunk, after.Chunk);
            Assert.Equal(before.Row, after.Row);
            Assert.Throws<InvalidOperationException>(() => world.Set(entity, new Velocity()));
            Assert.Throws<InvalidOperationException>(() => world.Set(default(EntityHandle), new Position()));
            Assert.Equal(2, world.RegisterComponent<Health>());
            Assert.Equal(3, world.ReadOnly.Read<Position>(entity).X);
            world.Destroy(entity);
            Assert.Throws<InvalidOperationException>(() => world.Access.Set(entity, new Position()));
        }

        [Fact]
        public void DeferredCreateIsOneCommandInFinalArchetypeWithoutWorldRegistrationAtRecording()
        {
            World world = new(chunkCapacity: 1);
            CommandBuffer buffer = new(world);
            var one = buffer.Writer.Create(new Health { Value = 1 });
            var two = buffer.Writer.Create(new Position { X = 2 }, new Velocity { X = 3 });
            var three = buffer.Writer.Create(new Position { X = 4 }, new Velocity { X = 5 }, new Health { Value = 6 });
            Assert.Equal(3, buffer.Count);
            Assert.Equal(0, world.EntityCount);
            Assert.Equal(1, world.RegisterComponent<Health>());
            buffer.Playback();
            Assert.Empty(world.EmptyArchetype.Chunks);
            int p = world.RegisterComponent<Position>();
            Assert.Empty(world.GetOrCreateArchetype([p]).Chunks);
            Assert.Equal(1, world.Read<Health>(buffer.Resolve(one)).Value);
            Assert.Equal(2, world.Read<Position>(buffer.Resolve(two)).X);
            Assert.Equal(3, world.Read<Velocity>(buffer.Resolve(two)).X);
            Assert.Equal(4, world.Read<Position>(buffer.Resolve(three)).X);
            Assert.Equal(5, world.Read<Velocity>(buffer.Resolve(three)).X);
            Assert.Equal(6, world.Read<Health>(buffer.Resolve(three)).Value);
        }

        [Fact]
        public void DeferredSetCopiesPayloadAndFollowsStructuralCommandOrder()
        {
            World world = new();
            var existing = world.Create(new Position { X = 1 });
            CommandBuffer buffer = new(world);
            Position value = new() { X = 2 };
            buffer.Writer.Set(existing, in value);
            value.X = 99;
            Assert.Equal(1, world.Read<Position>(existing).X);
            var ticket = buffer.Writer.Create(new Position { X = 3 }, new Velocity { X = 4 });
            buffer.Writer.Set(ticket, new Position { X = 5 });
            buffer.Writer.Remove<Position>(ticket);
            buffer.Writer.Add(ticket, new Position { X = 6 });
            buffer.Writer.Set(ticket, new Position { X = 7 });
            buffer.Playback();
            Assert.Equal(2, world.Read<Position>(existing).X);
            Assert.Equal(7, world.Read<Position>(buffer.Resolve(ticket)).X);
            Assert.Equal(4, world.Read<Velocity>(buffer.Resolve(ticket)).X);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void SetPlaybackFailureKeepsPrefixDiscardsSuffixAndReportsOperation(bool destroy)
        {
            World world = new();
            CommandBuffer buffer = new(world);
            var ticket = buffer.Create(new Position { X = 1 });
            buffer.Set(ticket, new Position { X = 2 });
            if (destroy) buffer.Destroy(ticket);
            else buffer.Remove<Position>(ticket);
            buffer.Set(ticket, new Position { X = 3 });
            var skipped = buffer.Create(new Health());
            var error = Assert.Throws<InvalidOperationException>(() => buffer.Playback());
            Assert.Contains("index=3", error.Message);
            Assert.Contains("operation=Set", error.Message);
            Assert.IsType<InvalidOperationException>(error.InnerException);
            var entity = buffer.Resolve(ticket);
            Assert.Equal(!destroy, world.IsAlive(entity));
            Assert.False(world.Has<Position>(entity));
            Assert.False(buffer.TryResolve(skipped, out _));
            Assert.Equal(0, buffer.Count);
            buffer.Playback();
            Assert.Equal(entity, buffer.Resolve(ticket));
            buffer.Create(new Health());
            Assert.False(buffer.TryResolve(ticket, out _));
        }

        [Fact]
        public void SetChecksTicketOwnershipAndMissingComponentsOnlyAtPlayback()
        {
            World world = new();
            CommandBuffer buffer = new(world);
            CommandBuffer other = new(world);
            var ticket = buffer.Create(new Position());
            Assert.Throws<ArgumentException>(() => other.Writer.Set(ticket, new Position()));
            Assert.Throws<ArgumentException>(() => buffer.Set(default(DeferredEntity), new Position()));
            buffer.Playback();
            Assert.Throws<ArgumentException>(() => buffer.Set(ticket, new Position()));
            var entity = buffer.Resolve(ticket);
            buffer.Set(entity, new Velocity());
            var error = Assert.Throws<InvalidOperationException>(() => buffer.Playback());
            Assert.Contains("index=0, operation=Set", error.Message);
            buffer.Set(default(EntityHandle), new Position());
            Assert.Throws<InvalidOperationException>(() => buffer.Playback());
            buffer.Clear();
            Assert.Throws<ArgumentException>(() => buffer.Set(ticket, new Position()));
        }

        [Fact]
        public void TypedRecordingDuringQueryPreservesBatchOnPlaybackRejection()
        {
            World world = new();
            world.Create(new Position { X = 42 });
            CommandBuffer buffer = new(world);
            DeferredEntity ticket = default;
            foreach (var chunk in world.ReadOnly.Query<Position>())
            {
                ticket = buffer.Writer.Create(in chunk.Read<Position>()[0], new Health { Value = 9 });
                Assert.Throws<InvalidOperationException>(() => buffer.Playback());
                Assert.Equal(1, buffer.Count);
            }
            buffer.Playback();
            Assert.Equal(42, world.Read<Position>(buffer.Resolve(ticket)).X);
        }

        [Fact]
        public void PublicVocabularyRespectsViewCapabilities()
        {
            foreach (var type in new[] { typeof(World), typeof(SystemWorld), typeof(ReadOnlyWorld), typeof(CommandWriter), typeof(CommandBuffer) })
                foreach (string alias in new[] { "CreateEntity", "DestroyEntity", "Get", "GetRef" })
                    Assert.DoesNotContain(type.GetMethods(), method => method.Name == alias);
            Assert.DoesNotContain(typeof(ReadOnlyWorld).GetMethods(), method => method.Name is "Set" or "Write");
        }
    }
}
