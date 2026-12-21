using MBG.Engine.Ecs.Commands.Deferred;
using MBG.Engine.Ecs.Entities;

namespace MBG.Engine.Ecs.Commands
{
    /// <summary>Write-only structural commands for one system's current batch.</summary>
    public readonly struct CommandWriter
    {
        private readonly CommandBuffer _buffer;

        internal CommandWriter(CommandBuffer buffer) => _buffer = buffer;

        public DeferredEntity CreateEntity() => _buffer.CreateEntity();

        public void DestroyEntity(EntityHandle entity) => _buffer.DestroyEntity(entity);
        public void DestroyEntity(DeferredEntity entity) => _buffer.DestroyEntity(entity);

        public void Add<T>(EntityHandle entity, in T value) where T : unmanaged => _buffer.Add(entity, value);
        public void Add<T>(DeferredEntity entity, in T value) where T : unmanaged => _buffer.Add(entity, value);

        public void Remove<T>(EntityHandle entity) where T : unmanaged => _buffer.Remove<T>(entity);
        public void Remove<T>(DeferredEntity entity) where T : unmanaged => _buffer.Remove<T>(entity);
    }
}
