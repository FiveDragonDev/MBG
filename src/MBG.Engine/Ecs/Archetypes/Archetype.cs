namespace MBG.Engine.Ecs.Archetypes
{
    /// <summary>An immutable, canonical component set with a stable registry-local ID.</summary>
    public sealed class Archetype
    {
        public int ArchetypeId { get; }
        public ReadOnlySpan<int> ComponentIds => _componentIds;
        public ArchetypeSignature Signature { get; }

        internal Archetype? NextWithSameHash { get; }

        private readonly int[] _componentIds;

        internal Archetype(int archetypeId, ReadOnlySpan<int> componentIds, Archetype? nextWithSameHash)
        {
            ArchetypeId = archetypeId;
            _componentIds = componentIds.ToArray();
            Signature = new(_componentIds);
            NextWithSameHash = nextWithSameHash;
        }
    }
}
