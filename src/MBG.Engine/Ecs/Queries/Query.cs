using MBG.Engine.Ecs.Archetypes;
using MBG.Engine.Ecs.Execution;

namespace MBG.Engine.Ecs.Queries
{
    /// <summary>Immutable filters with a lazy cache of matching archetypes. Not thread-safe.</summary>
    public sealed class Query
    {
        internal IReadOnlyList<Archetype> Matches => _matches;

        internal WorldExecution Execution { get; }

        private readonly World _owner;
        private readonly ArchetypeRegistry _archetypes;

        private readonly ArchetypeSignature _all;
        private readonly ArchetypeSignature _none;

        private readonly List<Archetype> _matches = [];

        private int _scanned;

        internal Query(World world, ArchetypeRegistry archetypes, WorldExecution execution, int[] all, int[] none)
        {
            _owner = world;
            _archetypes = archetypes;
            Execution = execution;
            _all = new(all);
            _none = new(none);
        }

        internal void ValidateOwner(World world)
        {
            if (!ReferenceEquals(world, _owner))
                throw new ArgumentException("The query belongs to another world.");
        }

        internal void Refresh()
        {
            var registry = _archetypes;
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
