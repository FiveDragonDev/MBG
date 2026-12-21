using MBG.Engine.Ecs.Entities;
using Xunit;

namespace MBG.Engine.Tests.Entities
{
    public class EntityManagerTests
    {
        [Fact]
        public void ReusedIdDoesNotReviveDestroyedHandle()
        {
            EntityManager manager = new(0);

            var first = manager.Create();
            Assert.True(first.IsValid);
            Assert.True(manager.Destroy(first));
            Assert.False(manager.Destroy(first));

            var second = manager.Create();
            Assert.Equal(first.Id, second.Id);
            Assert.Equal(first.Gen + 1, second.Gen);

            Assert.False(manager.IsAlive(first));
            Assert.False(manager.Destroy(first));
            Assert.True(manager.IsAlive(second));

            Assert.Single(manager.GetEntitiesSnapshot());
        }

        [Fact]
        public void InvalidAndUnknownHandlesAreRejected()
        {
            EntityManager manager = new();

            var live = manager.Create();
            EntityHandle[] invalid = [
                EntityHandle.None,
                EntityHandle.FromRawUnsafe(EntityHandle.MaxIdValue),
                EntityHandle.FromIdGen(EntityHandle.MaxIdValue, 1),
                EntityHandle.FromIdGen(live.Id, live.Gen + 1)
            ];

            foreach (var entity in invalid)
            {
                Assert.False(manager.IsAlive(entity));
                Assert.False(manager.Destroy(entity));
            }

            Assert.True(manager.IsAlive(live));
        }

        [Fact]
        public void ClearInvalidatesHandlesIncludingPreviouslyReusedIds()
        {
            EntityManager manager = new();

            var old = Enumerable.Range(0, 20).Select(_ => manager.Create()).ToArray();

            manager.Destroy(old[3]);
            var reused = manager.Create();
            int capacity = manager.Capacity;

            manager.Clear();
            manager.Clear();

            Assert.Empty(manager.GetEntitiesSnapshot());
            Assert.Equal(capacity, manager.Capacity);

            for (int i = 0; i < old.Length; i++) manager.Create();

            Assert.All(old, entity => Assert.False(manager.IsAlive(entity)));
            Assert.False(manager.IsAlive(reused));
            Assert.Equal(old.Length, manager.Count);
        }

        [Fact]
        public void RandomLifetimesMatchLiveSetAcrossGrowthAndSwapRemoval()
        {
            EntityManager manager = new(0);
            HashSet<EntityHandle> live = [];
            List<EntityHandle> dead = [];
            Random random = new(42);

            for (int i = 0; i < 2000; i++)
            {
                if (live.Count == 0 || random.Next(3) != 0)
                    Assert.True(live.Add(manager.Create()));
                else
                {
                    var entity = live.ElementAt(random.Next(live.Count));
                    Assert.True(manager.Destroy(entity));

                    live.Remove(entity);
                    dead.Add(entity);
                }

                Assert.Equal(live.Count, manager.Count);
                Assert.True(live.SetEquals(manager.GetEntitiesSnapshot()));
                Assert.All(live, entity => Assert.True(manager.IsAlive(entity)));
            }

            Assert.All(dead, entity => Assert.False(manager.IsAlive(entity)));
        }

        [Fact]
        public void SnapshotAllowsDestructionDuringIteration()
        {
            EntityManager manager = new();
            for (int i = 0; i < 10; i++) manager.Create();

            Span<EntityHandle> snapshot = stackalloc EntityHandle[manager.Count];
            manager.CopyTo(snapshot);

            Assert.Throws<ArgumentException>(() => manager.CopyTo(new EntityHandle[1]));

            foreach (var entity in snapshot) Assert.True(manager.Destroy(entity));

            Assert.Empty(manager.GetEntitiesSnapshot());
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void SnapshotSurvivesStructuralChange(bool create)
        {
            EntityManager manager = new();
            
            var entity = manager.Create();
            var snapshot = manager.GetEntitiesSnapshot();
            var enumerator = snapshot.GetEnumerator();

            Assert.True(enumerator.MoveNext());

            if (create) manager.Create();
            else manager.Destroy(entity);
            
            Assert.False(enumerator.MoveNext());
            Assert.Equal(entity, Assert.Single(snapshot));
        }

        [Fact]
        public void ReservingCapacityPreservesEntitiesAndValidatesLimits()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new EntityManager(-1));

            EntityManager manager = new(0);
            var entity = manager.Create();
            manager.EnsureCapacity(100);

            Assert.True(manager.Capacity >= 100);
            Assert.True(manager.IsAlive(entity));
            Assert.Single(manager.GetEntitiesSnapshot());

            Assert.Throws<ArgumentOutOfRangeException>(() => manager.EnsureCapacity(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.EnsureCapacity(EntityManager.MaxCapacity + 1));
        }
    }
}
