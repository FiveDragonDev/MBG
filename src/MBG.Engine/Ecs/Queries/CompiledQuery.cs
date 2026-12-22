using MBG.Engine.Ecs.Archetypes;
using MBG.Engine.Ecs.Components;
using MBG.Engine.Ecs.Execution;

namespace MBG.Engine.Ecs.Queries
{
    /// <summary>World-local filter compilation and lazy archetype cache. Not thread-safe.</summary>
    internal sealed class CompiledQuery
    {
        internal IReadOnlyList<Archetype> Matches => _matches;

        internal WorldExecution Execution { get; }

        private readonly ComponentRegistry _components;
        private readonly QueryDescription _description;
        private readonly ArchetypeRegistry _archetypes;

        private ArchetypeSignature _all;
        private ArchetypeSignature _none;

        private int _componentCount = -1;
        private bool _missingRequired;

        private readonly List<Archetype> _matches = [];

        private int _scanned;

        internal CompiledQuery(ComponentRegistry components, ArchetypeRegistry archetypes, WorldExecution execution, QueryDescription description)
        {
            _components = components;
            _description = description;
            _archetypes = archetypes;
            Execution = execution;
        }

        private void Compile()
        {
            _matches.Clear();
            _scanned = 0;
            _missingRequired = false;

            List<int> all = [], none = [];
            
            foreach (var type in _description.All)
            {
                if (_components.TryGetId(type, out int id)) all.Add(id);
                else _missingRequired = true;
            }
            
            foreach (var type in _description.None)
                if (_components.TryGetId(type, out int id))
                    none.Add(id);

            all.Sort();
            none.Sort();
            
            _all = new([.. all]);
            _none = new([.. none]);
            
            _componentCount = _components.Count;
        }

        internal void Refresh()
        {
            if (_componentCount != _components.Count) Compile();
            if (_missingRequired) return;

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
