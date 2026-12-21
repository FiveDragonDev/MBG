using MBG.Engine.Ecs.Components;
using MBG.Engine.Ecs.Storage;

namespace MBG.Engine.Ecs.Archetypes
{
    /// <summary>An immutable, canonical component set with a stable registry-local ID.</summary>
    public sealed class Archetype
    {
        public int ArchetypeId { get; }

        public ReadOnlySpan<int> ComponentIds => _componentIds;
        public ArchetypeSignature Signature { get; }

        public IReadOnlyList<Chunk> Chunks { get; }

        internal ArchetypeRegistry Registry { get; }
        internal ComponentTypeInfo[] ComponentTypes { get; }
        internal Archetype? NextWithSameHash { get; }

        private readonly List<Chunk> _chunks = [];
        private readonly int[] _componentIds;

        internal Archetype(ArchetypeRegistry registry, ComponentRegistry components, int archetypeId,
            ReadOnlySpan<int> componentIds, Archetype? nextWithSameHash)
        {
            Registry = registry;
            ArchetypeId = archetypeId;

            _componentIds = componentIds.ToArray();
            ComponentTypes = new ComponentTypeInfo[_componentIds.Length];
            for (int i = 0; i < _componentIds.Length; i++) ComponentTypes[i] = components.GetInfo(_componentIds[i]);

            Chunks = _chunks.AsReadOnly();
            Signature = new(_componentIds);
            NextWithSameHash = nextWithSameHash;
        }

        internal Chunk GetOrCreateChunk(int capacity)
        {
            foreach (var chunk in _chunks)
                if (chunk.Count < chunk.Capacity) return chunk;

            Chunk created = new(this, capacity);
            _chunks.Add(created);
            return created;
        }
    }
}
