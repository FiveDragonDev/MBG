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
        public ref readonly T Read<T>(EntityHandle entity) where T : unmanaged => ref _world.Read<T>(entity);
        public ref T Write<T>(EntityHandle entity) where T : unmanaged => ref _world.Write<T>(entity);
        public void Set<T>(EntityHandle entity, in T value) where T : unmanaged => _world.Set(entity, value);

        public WritableQueryEnumerable Query(QueryDescription description) => new(_world.GetQuery(description));

        public WritableQueryEnumerable Query<T>()
            where T : unmanaged => Query(RequiredQuery<T>.Description);

        public WritableQueryEnumerable Query<T1, T2>()
            where T1 : unmanaged
            where T2 : unmanaged => Query(RequiredQuery<T1, T2>.Description);
        
        public WritableQueryEnumerable Query<T1, T2, T3>()
            where T1 : unmanaged
            where T2 : unmanaged
            where T3 : unmanaged => Query(RequiredQuery<T1, T2, T3>.Description);
    }
}
