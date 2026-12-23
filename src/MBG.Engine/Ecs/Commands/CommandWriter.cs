using MBG.Engine.Ecs.Commands.Deferred;
using MBG.Engine.Ecs.Entities;

namespace MBG.Engine.Ecs.Commands
{
    /// <summary>Write-only structural commands for one system's current batch.</summary>
    public readonly struct CommandWriter
    {
        private readonly CommandBuffer _buffer;

        internal CommandWriter(CommandBuffer buffer) => _buffer = buffer;

        public DeferredEntity Create() => _buffer.Create();
        
        public DeferredEntity Create<T1>(in T1 first)
            where T1 : unmanaged => _buffer.Create(first);

        public DeferredEntity Create<T1, T2>(in T1 first, in T2 second)
            where T1 : unmanaged
            where T2 : unmanaged => _buffer.Create(first, second);
        
        public DeferredEntity Create<T1, T2, T3>(in T1 first, in T2 second, in T3 third)
            where T1 : unmanaged
            where T2 : unmanaged
            where T3 : unmanaged => _buffer.Create(first, second, third);

        public void Destroy(EntityHandle entity) => _buffer.Destroy(entity);
        public void Destroy(DeferredEntity entity) => _buffer.Destroy(entity);

        public void Add<T>(EntityHandle entity, in T value) where T : unmanaged => _buffer.Add(entity, value);
        public void Add<T>(DeferredEntity entity, in T value) where T : unmanaged => _buffer.Add(entity, value);

        public void Set<T>(EntityHandle entity, in T value) where T : unmanaged => _buffer.Set(entity, value);
        public void Set<T>(DeferredEntity entity, in T value) where T : unmanaged => _buffer.Set(entity, value);

        public void Remove<T>(EntityHandle entity) where T : unmanaged => _buffer.Remove<T>(entity);
        public void Remove<T>(DeferredEntity entity) where T : unmanaged => _buffer.Remove<T>(entity);

        public void AddTag<T>(EntityHandle entity) where T : unmanaged, ITag => _buffer.AddTag<T>(entity);
        public void AddTag<T>(DeferredEntity entity) where T : unmanaged, ITag => _buffer.AddTag<T>(entity);

        public void RemoveTag<T>(EntityHandle entity) where T : unmanaged, ITag => _buffer.RemoveTag<T>(entity);
        public void RemoveTag<T>(DeferredEntity entity) where T : unmanaged, ITag => _buffer.RemoveTag<T>(entity);
    }
}
