using MBG.Engine.Ecs.Archetypes;
using MBG.Engine.Ecs.Components;
using MBG.Engine.Ecs.Execution;

namespace MBG.Engine.Ecs.Queries
{
    /// <summary>Builds reusable world-local queries. Component types must already be registered.</summary>
    public sealed class QueryBuilder
    {
        private readonly World _world;
        private readonly ComponentRegistry _components;
        private readonly ArchetypeRegistry _archetypes;
        private readonly WorldExecution _execution;

        private readonly HashSet<int> _all = [];
        private readonly HashSet<int> _none = [];

        internal QueryBuilder(World world, ComponentRegistry components, ArchetypeRegistry archetypes, WorldExecution execution)
        {
            _world = world;
            _components = components;
            _archetypes = archetypes;
            _execution = execution;
        }

        public Query Build() => new(_world, _archetypes, _execution, [.. _all.Order()], [.. _none.Order()]);

        public QueryBuilder WithAll<T>() where T : unmanaged
        {
            _all.Add(RequireComponentId<T>());
            return this;
        }

        public QueryBuilder Without<T>() where T : unmanaged
        {
            _none.Add(RequireComponentId<T>());
            return this;
        }

        private int RequireComponentId<T>() where T : unmanaged =>
            _components.TryGetId<T>(out int id) ? id :
                throw new InvalidOperationException("Register the component before building a query.");
    }
}
