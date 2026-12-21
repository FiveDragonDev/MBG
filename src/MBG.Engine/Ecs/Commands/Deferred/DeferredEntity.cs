namespace MBG.Engine.Ecs.Commands.Deferred
{
    /// <summary>A buffer-local creation ticket. Default, foreign and expired tickets are rejected.</summary>
    public readonly struct DeferredEntity
    {
        internal CommandBuffer? Owner { get; }

        internal long Epoch { get; }
        internal int Index { get; }

        internal DeferredEntity(CommandBuffer owner, long epoch, int index)
        {
            Owner = owner;
            Epoch = epoch;
            Index = index;
        }
    }
}
