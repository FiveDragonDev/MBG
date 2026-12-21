namespace MBG.Engine.Ecs.Execution
{
    /// <summary>Coordinates system phases and query leases for one world.</summary>
    internal sealed class WorldExecution
    {
        private readonly HashSet<long> _queryLeases = [];

        private long _nextQueryLease;
        private bool _executingSystems;

        public void BeginSystems()
        {
            EnsureStructuralAccess();
            _executingSystems = true;
        }

        public void EndSystems() => _executingSystems = false;

        public long BeginQuery()
        {
            long lease = checked(++_nextQueryLease);
            _queryLeases.Add(lease);
            return lease;
        }

        public void EndQuery(long lease) => _queryLeases.Remove(lease);

        public void ValidateQuery(long lease)
        {
            if (!_queryLeases.Contains(lease))
                throw new InvalidOperationException("The query iteration has ended.");
        }

        public void EnsureStructuralAccess()
        {
            if (_executingSystems)
                throw new InvalidOperationException("Structural operations and playback are forbidden while systems execute.");
        
            if (_queryLeases.Count != 0)
                throw new InvalidOperationException("Structural changes are not allowed during query iteration.");
        }
    }
}
