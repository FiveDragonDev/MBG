using MBG.Engine.Ecs.Archetypes;
using MBG.Engine.Ecs.Components;
using Xunit;

namespace MBG.Engine.Tests.Ecs
{
    public class ArchetypeRegistryTests
    {
        private struct Left<T> where T : unmanaged { }
        private struct Right<T> where T : unmanaged { }

        private static void RegisterTree<T>(ComponentRegistry registry, int depth) where T : unmanaged
        {
            registry.GetId<T>();
            if (depth == 0) return;

            RegisterTree<Left<T>>(registry, depth - 1);
            RegisterTree<Right<T>>(registry, depth - 1);
        }

        private static ArchetypeRegistry CreateRegistry(int depth = 2)
        {
            ComponentRegistry components = new();

            RegisterTree<int>(components, depth);
            
            return new(components);
        }

        [Fact]
        public void DuplicatesAndUnregisteredIdsDoNotChangeRegistry()
        {
            var registry = CreateRegistry();

            Assert.Throws<ArgumentException>(() => registry.GetOrCreate([1, 1]));
            Assert.Throws<ArgumentException>(() => registry.GetOrCreate([2, 1, 2]));

            Assert.Throws<ArgumentOutOfRangeException>(() => registry.GetOrCreate([0]));
            Assert.Throws<ArgumentOutOfRangeException>(() => registry.GetOrCreate([-1]));
            Assert.Throws<ArgumentOutOfRangeException>(() => registry.GetOrCreate([8]));

            Assert.Equal(1, registry.Count);
        }

        [Fact]
        public void CallerInputAndLaterRegistrationsCannotMutateArchetype()
        {
            ComponentRegistry components = new();
            components.GetId<int>();
            components.GetId<long>();

            ArchetypeRegistry registry = new(components);
            int[] input = [2, 1];
            var first = registry.GetOrCreate(input);
            var signature = first.Signature;
            Assert.Equal([2, 1], input);

            input[0] = 999;
            int third = components.GetId<byte>();
            registry.GetOrCreate([third, 1]);

            Assert.Equal([1, 2], first.ComponentIds.ToArray());
            Assert.Equal(2, signature.Count);

            Assert.True(signature.Contains(2));
            Assert.False(signature.Contains(third));

            Assert.Same(first, registry.GetOrCreate([1, 2]));
        }

        [Fact]
        public void SignaturesSupportMaskBoundariesAndHighIds()
        {
            var registry = CreateRegistry(7);
            var signature = registry.GetOrCreate([1, 64, 65, 128, 129, 255]).Signature;

            foreach (int id in new[] { 1, 64, 65, 128, 129, 255 }) Assert.True(signature.Contains(id));
            foreach (int id in new[] { -1, 0, 2, 63, 66, 127, 130, 256 }) Assert.False(signature.Contains(id));

            Assert.True(signature.ContainsAll(registry.GetOrCreate([64, 129]).Signature));
            Assert.False(signature.ContainsAll(registry.GetOrCreate([64, 130]).Signature));

            Assert.False(registry.GetOrCreate([1]).Signature.ContainsAll(registry.GetOrCreate([65]).Signature));

            Assert.True(signature.Intersects(registry.GetOrCreate([129, 130]).Signature));
            Assert.True(signature.Intersects(registry.GetOrCreate([64]).Signature));
            Assert.False(signature.Intersects(registry.GetOrCreate([2, 130]).Signature));

            Assert.True(signature.ContainsAll(default));
            Assert.False(signature.Intersects(default));

            Assert.True(default(ArchetypeSignature).ContainsAll(registry.Empty.Signature));
            Assert.False(default(ArchetypeSignature).Contains(1));
        }

        [Fact]
        public void LargeUnsortedSetsUseSameCanonicalArchetypeAndRejectDuplicates()
        {
            var registry = CreateRegistry(7);
            
            int[] sorted = [.. Enumerable.Range(1, 255)];
            int[] reverse = [.. sorted.Reverse()];

            var archetype = registry.GetOrCreate(reverse);
            
            Assert.Same(archetype, registry.GetOrCreate(sorted));
            Assert.Same(archetype, registry.GetOrCreate(reverse));
            
            reverse[0] = reverse[^1];
            
            Assert.Throws<ArgumentException>(() => registry.GetOrCreate(reverse));
            
            Assert.Equal(sorted, archetype.ComponentIds.ToArray());
            Assert.Equal(2, registry.Count);
        }
    }
}
