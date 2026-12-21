using MBG.Engine.Ecs.Storage;

namespace MBG.Engine.Ecs.Components
{
    /// <summary>Registry-local component metadata and a factory for managed typed arrays.</summary>
    public abstract class ComponentTypeInfo
    {
        public int ComponentTypeId { get; }
        public Type RuntimeType { get; }
        public int Size { get; }

        internal ComponentTypeInfo(int componentTypeId, Type runtimeType, int size)
        {
            ComponentTypeId = componentTypeId;
            RuntimeType = runtimeType;
            Size = size;
        }

        /// <summary>Creates a zero-initialized array of the registered unmanaged type.</summary>
        public abstract Array CreateStorage(int capacity);

        internal abstract ComponentColumn CreateColumn(int capacity);
    }
}
