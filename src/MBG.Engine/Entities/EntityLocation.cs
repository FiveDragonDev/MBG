using MBG.Engine.Ecs.Storage;

namespace MBG.Engine.Entities
{
    /// <summary>A physical location snapshot, invalidated by structural changes. Default is invalid.</summary>
    public readonly struct EntityLocation
    {
        public Chunk? Chunk { get; }
        public int Row { get; }
        public bool IsValid => Chunk is not null;

        internal EntityLocation(Chunk chunk, int row)
        {
            Chunk = chunk;
            Row = row;
        }
    }
}
