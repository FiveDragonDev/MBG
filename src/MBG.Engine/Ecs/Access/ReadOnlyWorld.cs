using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Ecs.Queries.Iteration;

namespace MBG.Engine.Ecs.Access
{
    /// <summary>A read-only live view, not a snapshot. Refs expire on structural change.</summary>
    public readonly struct ReadOnlyWorld
    {
        public int EntityCount => _world.EntityCount;

        private readonly World _world;

        internal ReadOnlyWorld(World world) => _world = world;
        
        public bool IsAlive(EntityHandle entity) => _world.IsAlive(entity);
        public bool Has<T>(EntityHandle entity) where T : unmanaged => _world.Has<T>(entity);
        
        public ref readonly T Get<T>(EntityHandle entity) where T : unmanaged => ref _world.Get<T>(entity);
        
        public ReadOnlyQueryEnumerable Query(Query query) => new(_world, query);
    }
}
