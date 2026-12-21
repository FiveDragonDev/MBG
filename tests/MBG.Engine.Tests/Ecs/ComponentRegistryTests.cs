using MBG.Engine.Ecs.Components;
using System.Runtime.CompilerServices;
using Xunit;

namespace MBG.Engine.Tests.Ecs
{
    public class ComponentRegistryTests
    {
        private struct Position
        {
            public long X;
            public long Y;
            public long Z;
        }
        private struct Velocity
        {
            public int X;
        }

        [Fact]
        public void RepeatedRegistrationReturnsSameIdAndMetadata()
        {
            ComponentRegistry registry = new();
            int id = registry.GetId<Position>();
            var info = registry.GetInfo(id);

            Assert.True(id > 0);
            Assert.Equal(id, registry.GetId<Position>());
            Assert.Same(info, registry.GetInfo(id));
            Assert.Equal(1, registry.Count);
        }

        [Fact]
        public void DifferentTypesHaveDistinctRegistryLocalIds()
        {
            ComponentRegistry registry = new();
            int position = registry.GetId<Position>();
            int velocity = registry.GetId<Velocity>();

            Assert.NotEqual(position, velocity);
            Assert.Equal(2, registry.Count);

            ComponentRegistry other = new();
            Assert.Equal(position, other.GetId<Velocity>());

            Assert.Equal(typeof(Position), registry.GetInfo(position).RuntimeType);
            Assert.Equal(typeof(Velocity), other.GetInfo(position).RuntimeType);
        }

        [Fact]
        public void MetadataCreatesIndependentTypedZeroInitializedStorage()
        {
            ComponentRegistry registry = new();
            int id = registry.GetId<Position>();
            var info = registry.GetInfo(id);

            Assert.Equal(id, info.ComponentTypeId);
            Assert.Equal(typeof(Position), info.RuntimeType);
            Assert.Equal(Unsafe.SizeOf<Position>(), info.Size);
            
            Assert.True(info.Size > sizeof(ulong));

            var first = Assert.IsType<Position[]>(info.CreateStorage(3));
            var second = Assert.IsType<Position[]>(info.CreateStorage(3));
            first[0] = new Position { X = 1, Y = 2, Z = 3 };
            
            Assert.Equal(0L, second[0].X);
            Assert.Equal(0L, first[1].Y);
            Assert.Equal(3L, first[0].Z);

            Assert.Empty(Assert.IsType<Position[]>(info.CreateStorage(0)));
            Assert.Throws<ArgumentOutOfRangeException>(() => info.CreateStorage(-1));

            var velocity = Assert.IsType<Velocity[]>(registry.GetInfo(registry.GetId<Velocity>()).CreateStorage(1));
            velocity[0].X = 7;

            Assert.Equal(7, velocity[0].X);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(0)]
        [InlineData(2)]
        public void UnknownIdsAreRejected(int id)
        {
            ComponentRegistry registry = new();
            registry.GetId<Position>();
            Assert.Throws<ArgumentOutOfRangeException>(() => registry.GetInfo(id));
        }

        [Fact]
        public void RepeatedIdAndMetadataLookupDoesNotAllocate()
        {
            ComponentRegistry registry = new();
            int id = registry.GetId<Position>();
            for (int i = 0; i < 1000; i++) registry.GetInfo(registry.GetId<Position>());

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) registry.GetInfo(registry.GetId<Position>());
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.Equal(0L, allocated);
            Assert.Equal(id, registry.GetId<Position>());
        }
    }
}
