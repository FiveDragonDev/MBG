using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Ecs.Queries.Iteration;

namespace MBG.Engine.Ecs.Access
{
    /// <summary>Writes existing component values only. Refs expire on structural change.</summary>
    public readonly struct WorldAccess
    {
        private readonly World _world;

        internal WorldAccess(World world) => _world = world;

        public ref T Get<T>(EntityHandle entity) where T : unmanaged => ref _world.Get<T>(entity);

        public WritableQueryEnumerable Query(Query query) => new(_world, query);
    }
}
