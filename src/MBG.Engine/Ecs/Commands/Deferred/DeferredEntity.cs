using System.Runtime.CompilerServices;

namespace MBG.Engine.Ecs.Commands.Deferred
{
    /// <summary>A buffer-local creation ticket. Default, foreign and expired tickets are rejected.</summary>
    public readonly struct DeferredEntity : IEquatable<DeferredEntity>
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

        public static bool operator ==(DeferredEntity left, DeferredEntity right) => left.Equals(right);
        public static bool operator !=(DeferredEntity left, DeferredEntity right) => !(left == right);

        public bool Equals(DeferredEntity other) => ReferenceEquals(Owner, other.Owner) &&
            Epoch == other.Epoch && Index == other.Index;
        public override bool Equals(object? obj) => obj is DeferredEntity other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Owner is null ? 0 : RuntimeHelpers.GetHashCode(Owner), Epoch, Index);
    }
}
