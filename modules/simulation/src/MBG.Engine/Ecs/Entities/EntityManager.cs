using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Engine.Ecs.Entities
{
    /// <summary>Owns entity lifetimes and reuses IDs without reviving stale handles.</summary>
    public sealed class EntityManager
    {
        private struct Slot
        {
            public ulong Generation;
            public int DenseIndex;
            public int NextFree;

            public EntityLocation Location;
        }

        #region Constants

        public const int MaxCapacity = (int)EntityHandle.MaxIdValue + 1;

        private const int InvalidIndex = -1;

        #endregion

        #region Properties

        public int Count
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _entities.Count;
        }

        public int Capacity
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _slots.Length;
        }

        public ReadOnlySpan<EntityHandle> Entities
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => CollectionsMarshal.AsSpan(_entities);
        }

        #endregion

        private Slot[] _slots = [];
        private readonly List<EntityHandle> _entities = [];

        private int _slotCount;
        private int _freeHead = -1;

        public EntityManager(int initialCapacity = 64) => EnsureCapacity(initialCapacity);

        #region Entities

        public EntityHandle Create()
        {
            int id;

            if (_freeHead >= 0)
            {
                id = _freeHead;
                _freeHead = _slots[id].NextFree;
                _slots[id].NextFree = InvalidIndex;
            }
            else
            {
                if (_slotCount >= MaxCapacity)
                    throw new InvalidOperationException("All entity IDs are exhausted.");

                EnsureCapacity(_slotCount + 1);
                id = _slotCount++;
                _slots[id].Generation = 1;
                _slots[id].DenseIndex = InvalidIndex;
            }

            ref Slot slot = ref _slots[id];

            var entity = EntityHandle.FromIdGenUnsafe((uint)id, slot.Generation);
            slot.DenseIndex = _entities.Count;

            _entities.Add(entity);

            return entity;
        }

        public bool Destroy(EntityHandle entity)
        {
            if (!IsAlive(entity)) return false;

            if (_slots[(int)entity.Id].Location.IsValid)
                throw new InvalidOperationException("A stored entity must be detached by World before destruction.");

            int id = (int)entity.Id;
            ref Slot slot = ref _slots[id];

            int lastIndex = _entities.Count - 1;
            if (slot.DenseIndex != lastIndex)
            {
                EntityHandle moved = _entities[lastIndex];
                _entities[slot.DenseIndex] = moved;
                _slots[(int)moved.Id].DenseIndex = slot.DenseIndex;
            }
            _entities.RemoveAt(lastIndex);
            slot.DenseIndex = InvalidIndex;
            slot.Location = default;

            if (slot.Generation < EntityHandle.MaxGenValue)
            {
                slot.Generation++;
                slot.NextFree = _freeHead;
                _freeHead = id;
            }

            return true;
        }

        public bool IsAlive(EntityHandle entity)
        {
            if (!entity.IsValid || entity.Id >= (uint)_slotCount) return false;

            ref Slot slot = ref _slots[(int)entity.Id];
            return slot.DenseIndex >= 0 && slot.Generation == entity.Gen;
        }

        public bool TryGetLocation(EntityHandle entity, out EntityLocation location)
        {
            location = IsAlive(entity) ? _slots[(int)entity.Id].Location : default;
            return location.IsValid;
        }

        internal void SetLocation(EntityHandle entity, EntityLocation location)
        {
            if (!IsAlive(entity)) throw new InvalidOperationException("The entity is not alive.");
            if (location.IsValid && (location.Row < 0 || location.Row >= location.Chunk!.Count ||
                location.Chunk.Entities[location.Row] != entity))
                throw new ArgumentException("The location does not contain this entity.", nameof(location));
            _slots[(int)entity.Id].Location = location;
        }

        #endregion

        #region Collection

        public void Clear()
        {
            while (Count > 0) Destroy(_entities[^1]);
        }

        public void EnsureCapacity(int capacity)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(capacity);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(capacity, MaxCapacity);

            if (capacity <= Capacity) return;

            int doubledCapacity = Capacity <= MaxCapacity / 2 ? Capacity * 2 : MaxCapacity;
            int newCapacity = Math.Max(capacity, Math.Max(4, doubledCapacity));

            _entities.EnsureCapacity(newCapacity);

            Array.Resize(ref _slots, newCapacity);
        }

        public void CopyTo(Span<EntityHandle> destination)
        {
            if (destination.Length < Count)
                throw new ArgumentException("The destination is smaller than the entity count.", nameof(destination));

            Entities.CopyTo(destination);
        }

        /// <summary>Returns a stable copy, unaffected by subsequent entity lifetime changes.</summary>
        public IReadOnlyList<EntityHandle> GetEntitiesSnapshot() => Array.AsReadOnly([.. _entities]);

        #endregion
    }
}
