using MBG.Engine.Ecs.Storage;

namespace MBG.Engine.Ecs.Entities
{
    /// <summary>A physical location snapshot, invalidated by structural changes. Default is invalid.</summary>
    public readonly struct EntityLocation
    {
        public bool IsValid => Chunk is not null;

        public Chunk? Chunk { get; }
        public int Row { get; }

        internal EntityLocation(Chunk chunk, int row)
        {
            Chunk = chunk;
            Row = row;
        }
    }
}
