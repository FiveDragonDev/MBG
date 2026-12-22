using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Ecs.Queries.Iteration;

namespace MBG.Engine.Ecs.Access
{
    /// <summary>Writes existing component values only. Refs expire on structural change.</summary>
    public readonly struct SystemWorld
    {
        public int EntityCount => _world.EntityCount;

        private readonly World _world;

        internal SystemWorld(World world) => _world = world;

        public bool IsAlive(EntityHandle entity) => _world.IsAlive(entity);

        public bool Has<T>(EntityHandle entity) where T : unmanaged => _world.Has<T>(entity);
        public ref readonly T Read<T>(EntityHandle entity) where T : unmanaged => ref _world.Get<T>(entity);
        public ref T Write<T>(EntityHandle entity) where T : unmanaged => ref _world.Get<T>(entity);

        public WritableQueryEnumerable Query(Query query) => new(_world, query);
    }
}
