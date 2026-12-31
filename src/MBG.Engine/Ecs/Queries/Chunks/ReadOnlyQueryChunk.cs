using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Execution;
using MBG.Engine.Ecs.Storage;

namespace MBG.Engine.Ecs.Queries.Chunks
{
    /// <summary>Read-only occupied rows; valid only while its enumerator is active.</summary>
    public readonly ref struct ReadOnlyQueryChunk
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

        internal ReadOnlyQueryChunk(WorldExecution execution, long lease, Chunk chunk) => (_execution, _lease, _chunk) = (execution, lease, chunk);

        public bool Has<T>() where T : unmanaged
        {
            _execution.ValidateQuery(_lease);
            return _chunk.Has<T>();
        }

        public ReadOnlySpan<T> Read<T>() where T : unmanaged
        {
            _execution.ValidateQuery(_lease);
            return _chunk.GetSpan<T>();
        }
    }
}
