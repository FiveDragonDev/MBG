using MBG.Engine.Ecs.Storage;

namespace MBG.Engine.Ecs.Queries
{
    internal struct QueryCursor
    {
        internal Chunk Current
        {
            get
            {
                World.ValidateQuery(Lease);
                return _current ?? throw new InvalidOperationException("The enumerator is not positioned on a chunk.");
            }
        }

        private readonly Query _query;

        internal readonly World World;
        internal readonly long Lease;

        private int _archetype;
        private int _chunk;
        private Chunk? _current;

        internal QueryCursor(Query query)
        {
            query.Refresh();
            _query = query;
            World = query.Owner;
            Lease = World.BeginQuery();
            _archetype = 0;
            _chunk = 0;
            _current = null;
        }

        internal bool MoveNext()
        {
            World.ValidateQuery(Lease);
            while (_archetype < _query.Matches.Count)
            {
                var chunks = _query.Matches[_archetype].Chunks;
                while (_chunk < chunks.Count)
                {
                    var chunk = chunks[_chunk++];
                    if (chunk.Count == 0) continue;
                    _current = chunk;
                    return true;
                }
                _archetype++;
                _chunk = 0;
            }
            _current = null;
            return false;
        }

        internal readonly void Dispose() => World?.EndQuery(Lease);
    }

    public readonly struct ReadOnlyQueryEnumerable
    {
        public ref struct Enumerator
        {
            public ReadOnlyQueryChunk Current => new(_cursor.World, _cursor.Lease, _cursor.Current);

            private QueryCursor _cursor;
            
            internal Enumerator(Query query) => _cursor = new(query);

            public bool MoveNext() => _cursor.MoveNext();
            public void Dispose() => _cursor.Dispose();
        }

        private readonly Query _query;

        internal ReadOnlyQueryEnumerable(World world, Query query)
        {
            ArgumentNullException.ThrowIfNull(query);
            query.ValidateOwner(world);
            _query = query;
        }

        public Enumerator GetEnumerator() => new(_query);
    }

    public readonly struct WritableQueryEnumerable
    {
        public ref struct Enumerator
        {
            public WritableQueryChunk Current => new(_cursor.World, _cursor.Lease, _cursor.Current);

            private QueryCursor _cursor;

            internal Enumerator(Query query) => _cursor = new(query);

            public bool MoveNext() => _cursor.MoveNext();
            public readonly void Dispose() => _cursor.Dispose();
        }

        private readonly Query _query;

        internal WritableQueryEnumerable(World world, Query query)
        {
            ArgumentNullException.ThrowIfNull(query);
            query.ValidateOwner(world);
            _query = query;
        }

        public Enumerator GetEnumerator() => new(_query);
    }
}
