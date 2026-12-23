using MBG.Engine.Ecs.Archetypes;
using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Components;

namespace MBG.Engine.Ecs.Storage
{
    /// <summary>Fixed-capacity managed SoA storage. Structural changes are coordinated by World.</summary>
    public sealed class Chunk
    {
        public int Capacity => _entities.Length;
        public int Count { get; private set; }
        
        public ReadOnlySpan<EntityHandle> Entities => _entities.AsSpan(0, Count);

        public Archetype Archetype { get; }

        internal int StorageIndex { get; set; } = -1;
        internal int AvailableIndex { get; set; } = -1;

        private readonly Dictionary<Type, ComponentColumn> _byType = [];
        private readonly Dictionary<int, ComponentColumn> _byId = [];
        private readonly EntityHandle[] _entities;
        private readonly ComponentColumn[] _columns;

        internal Chunk(Archetype archetype, int capacity)
        {
            ArgumentNullException.ThrowIfNull(archetype);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

            Archetype = archetype;
            _entities = new EntityHandle[capacity];
            _columns = new ComponentColumn[archetype.ComponentTypes.Count(info => !info.IsTag)];

            int i = 0;
            foreach (var info in archetype.ComponentTypes)
            {
                if (info.IsTag) continue;
                var column = info.CreateColumn(capacity);

                _columns[i++] = column;
                _byType.Add(info.RuntimeType, column);
                _byId.Add(info.ComponentTypeId, column);
            }
        }

        /// <summary>The reference is valid only until the next structural change.</summary>
        internal ref T GetRef<T>(int row) where T : unmanaged
        {
            ComponentContract<T>.RequireValue();
            ValidateRow(row);
            
            if (!_byType.TryGetValue(typeof(T), out var column))
                throw new InvalidOperationException("The archetype does not contain this component.");

            return ref ((ComponentColumn<T>)column).GetRef(row);
        }

        internal int Add(EntityHandle entity)
        {
            if (!entity.IsValid) throw new ArgumentException("A valid entity handle is required.", nameof(entity));
            if (Count == Capacity) throw new InvalidOperationException("The chunk is full.");

            int row = Count++;
            _entities[row] = entity;
            if (Count == Capacity) Archetype.MarkFull(this);

            return row;
        }

        internal bool Has<T>() where T : unmanaged
        {
            foreach (var info in Archetype.ComponentTypes)
                if (info.RuntimeType == typeof(T)) return true;
            return false;
        }

        internal Span<T> GetSpan<T>() where T : unmanaged
        {
            ComponentContract<T>.RequireValue();
            if (!_byType.TryGetValue(typeof(T), out var column))
                throw new InvalidOperationException("The archetype does not contain this component.");
            return ((ComponentColumn<T>)column).GetSpan(Count);
        }

        /// <summary>Returns the entity moved into row, or None when the last row was removed.</summary>
        internal EntityHandle RemoveAt(int row)
        {
            ValidateRow(row);

            int last = Count - 1;
            EntityHandle moved = row == last ? EntityHandle.None : _entities[last];

            foreach (var column in _columns) column.RemoveAt(row, last);
            if (row != last) _entities[row] = moved;
            
            _entities[last] = default;
            Count = last;
            if (last == Capacity - 1) Archetype.MarkAvailable(this);
            
            return moved;
        }

        internal void CopyComponentTo(int componentTypeId, int sourceRow, Chunk destination, int destinationRow)
        {
            ArgumentNullException.ThrowIfNull(destination);
            ValidateRow(sourceRow);
            destination.ValidateRow(destinationRow);

            if (!ReferenceEquals(Archetype.Registry, destination.Archetype.Registry))
                throw new ArgumentException("Chunks must belong to the same archetype registry.", nameof(destination));

            if (!_byId.TryGetValue(componentTypeId, out var sourceColumn) ||
                !destination._byId.TryGetValue(componentTypeId, out var destinationColumn))
                throw new ArgumentException("Both chunks must contain the component.", nameof(componentTypeId));

            sourceColumn.CopyTo(sourceRow, destinationColumn, destinationRow);
        }

        private void ValidateRow(int row)
        {
            if ((uint)row >= (uint)Count)
                throw new ArgumentOutOfRangeException(nameof(row));
        }
    }
}
