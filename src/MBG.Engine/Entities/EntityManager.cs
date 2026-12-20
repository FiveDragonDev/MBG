using System.Collections;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Engine.Entities
{
    /// <summary>Owns entity lifetimes and reuses IDs without reviving stale handles.</summary>
    public sealed class EntityManager : IReadOnlyCollection<EntityHandle>
    {
        private struct Slot
        {
            public ulong Generation { get; set; }
            public int DenseIndex { get; set; }
            public int NextFree { get; set; }
        }

        #region Constants

        public const int MaxCapacity = (int)EntityHandle.MaxIdValue + 1;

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
            }
            else
            {
                if (_slotCount >= MaxCapacity)
                    throw new InvalidOperationException("All entity IDs are exhausted.");

                EnsureCapacity(_slotCount + 1);
                id = _slotCount++;
                _slots[id].Generation = 1;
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
            slot.DenseIndex = -1;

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

        #endregion

        #region Collection

        public void Clear()
        {
            for (int i = _entities.Count - 1; i >= 0; i--)
                Destroy(_entities[i]);
        }

        public void EnsureCapacity(int capacity)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(capacity);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(capacity, MaxCapacity);

            if (capacity <= Capacity) return;

            int newCapacity = Math.Max(capacity, Math.Min(MaxCapacity, Math.Max(4, Capacity * 2)));
            _entities.EnsureCapacity(newCapacity);

            Array.Resize(ref _slots, newCapacity);
        }

        public void CopyTo(Span<EntityHandle> destination)
        {
            if (destination.Length < Count)
                throw new ArgumentException("The destination is smaller than the entity count.", nameof(destination));

            CollectionsMarshal.AsSpan(_entities).CopyTo(destination);
        }

        public List<EntityHandle>.Enumerator GetEnumerator() => _entities.GetEnumerator();

        IEnumerator<EntityHandle> IEnumerable<EntityHandle>.GetEnumerator() => GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        #endregion
    }
}
