using MBG.Engine.Ecs.Execution;
using MBG.Engine.Ecs.Storage;

namespace MBG.Engine.Ecs.Queries.Iteration
{
    internal struct QueryCursor
    {
        internal readonly Chunk Current
        {
            get
            {
                Execution.ValidateQuery(Lease);
                return _current ?? throw new InvalidOperationException("The enumerator is not positioned on a chunk.");
            }
        }

        private readonly CompiledQuery _query;

        internal readonly WorldExecution Execution;
        internal readonly long Lease;

        private int _archetype;
        private int _chunk;
        private Chunk? _current;

        internal QueryCursor(CompiledQuery query)
        {
            query.Refresh();
            _query = query;
            Execution = query.Execution;
            Lease = Execution.BeginQuery();
            _archetype = 0;
            _chunk = 0;
            _current = null;
        }

        internal bool MoveNext()
        {
            Execution.ValidateQuery(Lease);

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

        internal readonly void Dispose() => Execution?.EndQuery(Lease);
    }
}
