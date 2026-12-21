using System.Runtime.CompilerServices;
using MBG.Engine.Ecs.Storage;
using System.Runtime.InteropServices;
using MBG.Engine.Entities;

namespace MBG.Engine.Ecs.Components
{
    /// <summary>Assigns positive, registry-local IDs to unmanaged component types. Not thread-safe.</summary>
    public sealed class ComponentRegistry
    {
        private sealed class TypeInfo<T>(int id) :
            ComponentTypeInfo(id, typeof(T), Unsafe.SizeOf<T>())
            where T : unmanaged
        {
            public override Array CreateStorage(int capacity)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(capacity);
                return new T[capacity];
            }

            internal override ComponentColumn CreateColumn(int capacity) => new ComponentColumn<T>(capacity);
            internal override void AddTo(World world, EntityHandle entity, ReadOnlySpan<byte> payload) =>
                world.Add(entity, MemoryMarshal.Read<T>(payload));
            internal override void RemoveFrom(World world, EntityHandle entity) => world.Remove<T>(entity);
        }

        public int Count => _types.Count;

        private readonly Dictionary<Type, ComponentTypeInfo> _byType = [];
        private readonly List<ComponentTypeInfo> _types = [];

        /// <summary>Registers T on first use; subsequent calls reuse its ID without allocating.</summary>
        public int GetId<T>() where T : unmanaged
        {
            if (_byType.TryGetValue(typeof(T), out var existing)) return existing.ComponentTypeId;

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
        public bool TryGetId<T>(out int componentTypeId) where T : unmanaged
        {
            bool found = _byType.TryGetValue(typeof(T), out var info);
            componentTypeId = found ? info!.ComponentTypeId : 0;
            return found;
        }

        internal bool IsRegistered(int componentTypeId) => componentTypeId > 0 && componentTypeId <= Count;
    }
}
