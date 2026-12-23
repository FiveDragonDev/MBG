using MBG.Engine.Ecs.Entities;

namespace MBG.Engine.Ecs.Components
{
    internal interface ICreationValues
    {
        void Validate();
        int Register(World world, Span<int> ids);
        void Initialize(World world, EntityHandle entity);
    }

    internal readonly struct CreationValues<T1>(T1 first) : ICreationValues where T1 : unmanaged
    {
        private readonly T1 _first = first;

        public readonly void Validate() => ComponentContract<T1>.Validate();

        public readonly int Register(World world, Span<int> ids)
        {
            ids[0] = world.RegisterComponent<T1>();
            return 1;
        }

        public readonly void Initialize(World world, EntityHandle entity)
        {
            if (!ComponentContract<T1>.IsTag) world.Set(entity, _first);
        }
    }

    internal readonly struct CreationValues<T1, T2>(T1 first, T2 second) : ICreationValues
        where T1 : unmanaged where T2 : unmanaged
    {
        private readonly T1 _first = first;
        private readonly T2 _second = second;

        public readonly void Validate()
        {
            if (typeof(T1) == typeof(T2))
                throw new ArgumentException("Creation requires distinct component types.");
            ComponentContract<T1>.Validate();
            ComponentContract<T2>.Validate();
        }

        public readonly int Register(World world, Span<int> ids)
        {
            ids[0] = world.RegisterComponent<T1>();
            ids[1] = world.RegisterComponent<T2>();
            return 2;
        }

        public readonly void Initialize(World world, EntityHandle entity)
        {
            if (!ComponentContract<T1>.IsTag) world.Set(entity, _first);
            if (!ComponentContract<T2>.IsTag) world.Set(entity, _second);
        }
    }

    internal readonly struct CreationValues<T1, T2, T3>(T1 first, T2 second, T3 third) : ICreationValues
        where T1 : unmanaged where T2 : unmanaged where T3 : unmanaged
    {
        private readonly T1 _first = first;
        private readonly T2 _second = second;
        private readonly T3 _third = third;

        public readonly void Validate()
        {
            if (typeof(T1) == typeof(T2) || typeof(T1) == typeof(T3) || typeof(T2) == typeof(T3))
                throw new ArgumentException("Creation requires distinct component types.");
            ComponentContract<T1>.Validate();
            ComponentContract<T2>.Validate();
            ComponentContract<T3>.Validate();
        }

        public readonly int Register(World world, Span<int> ids)
        {
            ids[0] = world.RegisterComponent<T1>();
            ids[1] = world.RegisterComponent<T2>();
            ids[2] = world.RegisterComponent<T3>();
            return 3;
        }

        public readonly void Initialize(World world, EntityHandle entity)
        {
            if (!ComponentContract<T1>.IsTag) world.Set(entity, _first);
            if (!ComponentContract<T2>.IsTag) world.Set(entity, _second);
            if (!ComponentContract<T3>.IsTag) world.Set(entity, _third);
        }
    }
}
