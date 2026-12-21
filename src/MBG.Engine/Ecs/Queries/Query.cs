using MBG.Engine.Ecs.Archetypes;

namespace MBG.Engine.Ecs.Queries
{
    /// <summary>Immutable filters with a lazy cache of matching archetypes. Not thread-safe.</summary>
    public sealed class Query
    {
        internal World Owner { get; }
        internal IReadOnlyList<Archetype> Matches => _matches;

        private readonly ArchetypeSignature _all;
        private readonly ArchetypeSignature _none;

        private readonly List<Archetype> _matches = [];

        private int _scanned;

        internal Query(World world, int[] all, int[] none)
        {
            Owner = world;
            _all = new(all);
            _none = new(none);
        }

        internal void ValidateOwner(World world)
        {
            if (!ReferenceEquals(world, Owner))
                throw new ArgumentException("The query belongs to another world.");
        }

        internal void Refresh()
        {
            var registry = Owner.Archetypes;
            while (_scanned < registry.Count)
            {
                var archetype = registry.GetAt(_scanned);
                if (archetype.Signature.ContainsAll(_all) && !archetype.Signature.Intersects(_none))
                    _matches.Add(archetype);
                _scanned++;
            }
        }
    }
}
