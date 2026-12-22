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
        private readonly List<int> _available = [];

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
            if (_available.Count != 0) return _chunks[_available[0]];

            Chunk created = new(this, capacity);
            
            _chunks.EnsureCapacity(checked(_chunks.Count + 1));
            _available.EnsureCapacity(_chunks.Count + 1);

            created.StorageIndex = _chunks.Count;
            
            _chunks.Add(created);
            MarkAvailable(created);
            
            return created;
        }

        internal void MarkAvailable(Chunk chunk)
        {
            if (chunk.StorageIndex < 0 || chunk.AvailableIndex >= 0) return;

            int position = _available.Count;
            _available.Add(chunk.StorageIndex);
            
            while (position > 0)
            {
                int parent = (position - 1) >> 1;
                if (_available[parent] < chunk.StorageIndex) break;

                SetAvailable(position, _available[parent]);
                position = parent;
            }

            SetAvailable(position, chunk.StorageIndex);
        }

        internal void MarkFull(Chunk chunk)
        {
            int position = chunk.AvailableIndex;
            if (position < 0) return;

            int last = _available[^1];
            _available.RemoveAt(_available.Count - 1);
            chunk.AvailableIndex = -1;
            
            if (position == _available.Count) return;

            if (position > 0 && last < _available[(position - 1) >> 1])
            {
                while (position > 0)
                {
                    int parent = (position - 1) >> 1;
                    if (_available[parent] < last) break;
            
                    SetAvailable(position, _available[parent]);
                    position = parent;
                }
            }
            else
            {
                while (position < _available.Count >> 1)
                {
                    int child = (position << 1) | 1;
                    if (child + 1 < _available.Count && _available[child + 1] < _available[child]) child++;
                    if (last < _available[child]) break;
                    SetAvailable(position, _available[child]);
                    position = child;
                }
            }
            SetAvailable(position, last);
        }

        private void SetAvailable(int position, int index)
        {
            _available[position] = index;
            _chunks[index].AvailableIndex = position;
        }
    }
}
