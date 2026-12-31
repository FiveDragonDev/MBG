using MBG.Engine.Ecs.Storage;

namespace MBG.Engine.Ecs.Components
{
    /// <summary>Registry-local component metadata and a factory for managed typed arrays.</summary>
    public abstract class ComponentTypeInfo
    {
        public int ComponentTypeId { get; }
        public Type RuntimeType { get; }
        /// <summary>Managed value size in bytes; zero for presence-only tags.</summary>
        public int Size { get; }
        public bool IsTag { get; }

        internal ComponentTypeInfo(int componentTypeId, Type runtimeType, int size, bool isTag)
        {
            ComponentTypeId = componentTypeId;
            RuntimeType = runtimeType;
            Size = size;
            IsTag = isTag;
        }

        /// <summary>Creates a zero-initialized component array. Tags throw InvalidOperationException.</summary>
        public abstract Array CreateStorage(int capacity);

        internal abstract ComponentColumn CreateColumn(int capacity);
    }
}
