using MBG.Engine.Ecs.Queries.Chunks;

namespace MBG.Engine.Ecs.Queries.Iteration
{
    public readonly struct WritableQueryEnumerable
    {
        public ref struct Enumerator
        {
            public WritableQueryChunk Current => new(_cursor.Execution, _cursor.Lease, _cursor.Current);

            private QueryCursor _cursor;

            internal Enumerator(CompiledQuery query) => _cursor = new(query);

            public bool MoveNext() => _cursor.MoveNext();
            public readonly void Dispose() => _cursor.Dispose();
        }

        private readonly CompiledQuery _query;

        internal WritableQueryEnumerable(CompiledQuery query) => _query = query;

        public Enumerator GetEnumerator() => new(_query);
    }
}
