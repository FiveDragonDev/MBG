using MBG.Engine.Ecs.Storage;
using MBG.Engine.Ecs.Execution;
using MBG.Engine.Ecs.Entities;

namespace MBG.Engine.Ecs.Queries.Chunks
{
    /// <summary>Writable component columns, read-only handles. Valid only during iteration.</summary>
    public readonly ref struct WritableQueryChunk
    {
        public int Count
        {
            get
            {
                _execution.ValidateQuery(_lease);
                return _chunk.Count;
            }
        }

        public ReadOnlySpan<EntityHandle> Entities
        {
            get
            {
                _execution.ValidateQuery(_lease);
                return _chunk.Entities;
            }
        }

        private readonly WorldExecution _execution;
        private readonly long _lease;
        private readonly Chunk _chunk;

        internal WritableQueryChunk(WorldExecution execution, long lease, Chunk chunk) => (_execution, _lease, _chunk) = (execution, lease, chunk);

        public bool Has<T>() where T : unmanaged
        {
            _execution.ValidateQuery(_lease);
            return _chunk.Has<T>();
        }

        public Span<T> Write<T>() where T : unmanaged
        {
            _execution.ValidateQuery(_lease);
            return _chunk.GetSpan<T>();
        }

        public ReadOnlySpan<T> Read<T>() where T : unmanaged => Write<T>();
    }
}
