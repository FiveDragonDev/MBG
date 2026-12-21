namespace MBG.Engine.Ecs.Storage
{
    internal sealed class ComponentColumn<T>(int capacity) : ComponentColumn where T : unmanaged
    {
        public override int Capacity => _values.Length;

        private readonly T[] _values = new T[capacity];

        public ref T GetRef(int row) => ref _values[row];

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

        public Span<T> GetSpan(int count) => _values.AsSpan(0, count);
    }
}
