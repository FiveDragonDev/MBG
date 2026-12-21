namespace MBG.Engine.Ecs.Storage
{
    // Row occupancy is owned by Chunk; columns always move and clear in lockstep.
    internal abstract class ComponentColumn
    {
        public abstract int Capacity { get; }

        public abstract void CopyTo(int sourceRow, ComponentColumn destination, int destinationRow);
        public abstract void RemoveAt(int row, int lastRow);
    }

}
