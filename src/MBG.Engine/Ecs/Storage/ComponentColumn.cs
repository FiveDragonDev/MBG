namespace MBG.Engine.Ecs.Storage
{
    // Row occupancy is owned by Chunk; columns always move and clear in lockstep.
    internal abstract class ComponentColumn
    {
        public abstract int Capacity { get; }

        public abstract void CopyTo(int sourceRow, ComponentColumn destination, int destinationRow);
        public abstract void RemoveAt(int row, int lastRow);
    }

    internal sealed class ComponentColumn<T>(int capacity) : ComponentColumn where T : unmanaged
    {
        public override int Capacity => _values.Length;
        public ref T GetRef(int row) => ref _values[row];

        private readonly T[] _values = new T[capacity];

        public override void CopyTo(int sourceRow, ComponentColumn destination, int destinationRow)
        {
            if (destination is not ComponentColumn<T> typed)
                throw new ArgumentException("Component column types must match.", nameof(destination));

            typed._values[destinationRow] = _values[sourceRow];
        }

        public override void RemoveAt(int row, int lastRow)
        {
            if (row != lastRow) _values[row] = _values[lastRow];
            _values[lastRow] = default;
        }
    }
}
