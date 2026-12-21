using MBG.Engine.Ecs.Components;
using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Engine.Ecs.Archetypes
{
    /// <summary>Interns component sets for one component registry. Not thread-safe.</summary>
    public sealed class ArchetypeRegistry
    {
        private const int StackCapacity = 128;

        public Archetype Empty { get; }
        public int Count { get; private set; }

        private readonly ComponentRegistry _components;
        private readonly Dictionary<int, Archetype> _byHash = [];
        private readonly List<Archetype> _ordered = [];

        public ArchetypeRegistry(ComponentRegistry components)
        {
            ArgumentNullException.ThrowIfNull(components);

            _components = components;
            Empty = GetOrCreate([]);
        }

        public Archetype GetOrCreate(ReadOnlySpan<int> componentIds)
        {
            bool sorted = true;
            for (int i = 0; i < componentIds.Length; i++)
            {
                if (!_components.IsRegistered(componentIds[i]))
                    throw new ArgumentOutOfRangeException(nameof(componentIds), "All component IDs must be registered.");

                if (i > 0 && componentIds[i - 1] >= componentIds[i]) sorted = false;
            }

            if (sorted) return GetOrCreateCanonical(componentIds);

            int[]? rented = null;
            Span<int> canonical = componentIds.Length <= StackCapacity ?
                stackalloc int[componentIds.Length] :
                (rented = ArrayPool<int>.Shared.Rent(componentIds.Length)).AsSpan(0, componentIds.Length);

            try
            {
                componentIds.CopyTo(canonical);
                canonical.Sort();

                for (int i = 1; i < canonical.Length; i++)
                    if (canonical[i - 1] == canonical[i])
                        throw new ArgumentException("Duplicate component IDs are not allowed.", nameof(componentIds));

                return GetOrCreateCanonical(canonical);
            }
            finally
            {
                if (rented is not null)
                    ArrayPool<int>.Shared.Return(rented);
            }
        }

        internal Archetype GetAt(int index) => Unsafe.Add(ref MemoryMarshal.GetReference(CollectionsMarshal.AsSpan(_ordered)), index);

        private Archetype GetOrCreateCanonical(ReadOnlySpan<int> componentIds)
        {
            HashCode hash = new();
            hash.Add(componentIds.Length);

            foreach (int id in componentIds) hash.Add(id);
            
            int key = hash.ToHashCode();

            _byHash.TryGetValue(key, out var first);
            for (var candidate = first; candidate is not null; candidate = candidate.NextWithSameHash)
                if (componentIds.SequenceEqual(candidate.ComponentIds)) return candidate;

            int nextCount = checked(Count + 1);
            _ordered.EnsureCapacity(nextCount);
            Archetype archetype = new(this, _components, Count, componentIds, first);
            
            _byHash[key] = archetype;
            _ordered.Add(archetype);
            Count = nextCount;
            
            return archetype;
        }
    }
}
