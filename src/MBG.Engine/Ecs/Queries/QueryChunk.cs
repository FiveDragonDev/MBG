using MBG.Engine.Ecs.Storage;
using MBG.Engine.Entities;

namespace MBG.Engine.Ecs.Queries
{
    /// <summary>Read-only occupied rows; valid only while its enumerator is active.</summary>
    public readonly ref struct ReadOnlyQueryChunk
    {
        public int Count
        {
            get
            {
                _world.ValidateQuery(_lease);
                return _chunk.Count;
            }
        }

        public ReadOnlySpan<EntityHandle> Entities
        {
            get
            {
                _world.ValidateQuery(_lease);
                return _chunk.Entities;
            }
        }

        private readonly World _world;
        private readonly long _lease;
        private readonly Chunk _chunk;

        internal ReadOnlyQueryChunk(World world, long lease, Chunk chunk) => (_world, _lease, _chunk) = (world, lease, chunk);

        public bool Has<T>() where T : unmanaged
        {
            _world.ValidateQuery(_lease);
            return _chunk.Has<T>();
        }

        public ReadOnlySpan<T> Get<T>() where T : unmanaged
        {
            _world.ValidateQuery(_lease);
            return _chunk.GetSpan<T>();
        }
    }

    /// <summary>Writable component columns, read-only handles. Valid only during iteration.</summary>
    public readonly ref struct WritableQueryChunk
    {
        public int Count
        {
            get
            {
                _world.ValidateQuery(_lease);
                return _chunk.Count;
            }
        }

        public ReadOnlySpan<EntityHandle> Entities
        {
            get
            {
                _world.ValidateQuery(_lease);
                return _chunk.Entities;
            }
        }

        private readonly World _world;
        private readonly long _lease;
        private readonly Chunk _chunk;

        internal WritableQueryChunk(World world, long lease, Chunk chunk) => (_world, _lease, _chunk) = (world, lease, chunk);

        public bool Has<T>() where T : unmanaged
        {
            _world.ValidateQuery(_lease);
            return _chunk.Has<T>();
        }

        public Span<T> Get<T>() where T : unmanaged
        {
            _world.ValidateQuery(_lease);
            return _chunk.GetSpan<T>();
        }

        public ReadOnlySpan<T> Read<T>() where T : unmanaged => Get<T>();
    }
}
