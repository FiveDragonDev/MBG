using MBG.Engine.Ecs.Queries;
using MBG.Engine.Entities;

namespace MBG.Engine.Ecs
{
    /// <summary>A read-only live view, not a snapshot. Refs expire on structural change.</summary>
    public readonly struct ReadOnlyWorld
    {
        private readonly World _world;
        internal ReadOnlyWorld(World world) => _world = world;
        public int EntityCount => _world.EntityCount;
        public bool IsAlive(EntityHandle entity) => _world.IsAlive(entity);
        public bool Has<T>(EntityHandle entity) where T : unmanaged => _world.Has<T>(entity);
        public ref readonly T Get<T>(EntityHandle entity) where T : unmanaged => ref _world.Get<T>(entity);
        public ReadOnlyQueryEnumerable Query(Query query) => new(_world, query);
    }
}
