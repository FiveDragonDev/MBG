namespace MBG.Engine.Ecs.Queries
{
    /// <summary>Builds reusable world-local queries. Component types must already be registered.</summary>
    public sealed class QueryBuilder
    {
        private readonly World _world;

        private readonly HashSet<int> _all = [];
        private readonly HashSet<int> _none = [];

        internal QueryBuilder(World world) => _world = world;

        public Query Build() => new(_world, [.. _all.Order()], [.. _none.Order()]);

        public QueryBuilder WithAll<T>() where T : unmanaged
        {
            _all.Add(_world.RequireComponentId<T>());
            return this;
        }

        public QueryBuilder Without<T>() where T : unmanaged
        {
            _none.Add(_world.RequireComponentId<T>());
            return this;
        }
    }
}
