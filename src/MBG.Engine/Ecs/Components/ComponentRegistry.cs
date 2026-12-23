using System.Runtime.CompilerServices;
using MBG.Engine.Ecs.Storage;

namespace MBG.Engine.Ecs.Components
{
    /// <summary>Assigns positive, registry-local IDs to unmanaged component types. Not thread-safe.</summary>
    public sealed class ComponentRegistry
    {
        private sealed class TypeInfo<T>(int id) :
            ComponentTypeInfo(id, typeof(T), ComponentContract<T>.IsTag ? 0 : Unsafe.SizeOf<T>(), ComponentContract<T>.IsTag)
            where T : unmanaged
        {
            public override Array CreateStorage(int capacity)
            {
                ComponentContract<T>.RequireValue();
                ArgumentOutOfRangeException.ThrowIfNegative(capacity);
                return new T[capacity];
            }

            internal override ComponentColumn CreateColumn(int capacity)
            {
                ComponentContract<T>.RequireValue();
                return new ComponentColumn<T>(capacity);
            }
        }

        public int Count => _types.Count;

        private readonly Dictionary<Type, ComponentTypeInfo> _byType = [];
        private readonly List<ComponentTypeInfo> _types = [];

        /// <summary>Registers T on first use; subsequent calls reuse its ID without allocating.</summary>
        public int GetId<T>() where T : unmanaged
        {
            if (_byType.TryGetValue(typeof(T), out var existing)) return existing.ComponentTypeId;

            ComponentContract<T>.Validate();
            int id = checked(_types.Count + 1);
            _types.EnsureCapacity(id);

            TypeInfo<T> info = new(id);
            
            _byType.Add(typeof(T), info);
            _types.Add(info);
            
            return id;
        }

        public ComponentTypeInfo GetInfo(int componentTypeId)
        {
            if (!IsRegistered(componentTypeId))
                throw new ArgumentOutOfRangeException(nameof(componentTypeId));

            return _types[componentTypeId - 1];
        }

        /// <summary>Looks up a component without registering it.</summary>
        public bool TryGetId<T>(out int componentTypeId) where T : unmanaged =>
            TryGetId(typeof(T), out componentTypeId);

        internal bool TryGetId(Type type, out int componentTypeId)
        {
            bool found = _byType.TryGetValue(type, out var info);
            componentTypeId = found ? info!.ComponentTypeId : 0;
            return found;
        }

        internal bool IsRegistered(int componentTypeId) => componentTypeId > 0 && componentTypeId <= Count;
    }
}
