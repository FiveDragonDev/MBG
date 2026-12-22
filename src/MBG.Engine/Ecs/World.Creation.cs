using MBG.Engine.Ecs.Components;
using MBG.Engine.Ecs.Entities;

namespace MBG.Engine.Ecs
{
    public sealed partial class World
    {
        public EntityHandle Create<T1>(in T1 first) where T1 : unmanaged =>
            CreateWithValues(new CreationValues<T1>(first));

        public EntityHandle Create<T1, T2>(in T1 first, in T2 second)
            where T1 : unmanaged where T2 : unmanaged =>
            CreateWithValues(new CreationValues<T1, T2>(first, second));

        public EntityHandle Create<T1, T2, T3>(in T1 first, in T2 second, in T3 third)
            where T1 : unmanaged where T2 : unmanaged where T3 : unmanaged =>
            CreateWithValues(new CreationValues<T1, T2, T3>(first, second, third));

        internal EntityHandle CreateWithValues<TValues>(TValues values) where TValues : unmanaged, ICreationValues
        {
            Execution.EnsureStructuralAccess();
            values.Validate();

            Span<int> ids = stackalloc int[3];
            int count = values.Register(this, ids);
            var entity = Create(_archetypes.GetOrCreate(ids[..count]));

            try
            {
                values.Initialize(this, entity);
                return entity;
            }
            catch
            {
                Destroy(entity);
                throw;
            }
        }
    }
}
