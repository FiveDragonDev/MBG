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
        public ref readonly T Read<T>(EntityHandle entity) where T : unmanaged => ref _world.Read<T>(entity);
        
        public ReadOnlyQueryEnumerable Query(QueryDescription description) => new(_world.GetQuery(description));
        
        public ReadOnlyQueryEnumerable Query<T>() where T : unmanaged => Query(RequiredQuery<T>.Description);
        
        public ReadOnlyQueryEnumerable Query<T1, T2>()
            where T1 : unmanaged
            where T2 : unmanaged => Query(RequiredQuery<T1, T2>.Description);

        public ReadOnlyQueryEnumerable Query<T1, T2, T3>()
            where T1 : unmanaged
            where T2 : unmanaged
            where T3 : unmanaged => Query(RequiredQuery<T1, T2, T3>.Description);
    }
}
