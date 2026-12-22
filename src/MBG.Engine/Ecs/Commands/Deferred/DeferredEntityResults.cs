using MBG.Engine.Ecs.Entities;

namespace MBG.Engine.Ecs.Commands.Deferred
{
    /// <summary>Creation results shared across registrations for one tick.</summary>
    internal sealed class DeferredEntityResults
    {
        public DeferredEntityResolver Resolver => new(this, _epoch);

        private readonly Dictionary<DeferredEntity, EntityHandle> _entities = [];

        private ulong _epoch;
        private bool _exhausted;

        public void Add(DeferredEntity deferred, EntityHandle entity)
        {
            if (_exhausted) throw new InvalidOperationException("Creation result epochs exhausted.");
            _entities.Add(deferred, entity);
        }

        public bool TryResolve(ulong epoch, DeferredEntity deferred, out EntityHandle entity)
        {
            entity = default;
            return !_exhausted && epoch == _epoch && _entities.TryGetValue(deferred, out entity);
        }

        public void Clear()
        {
            _entities.Clear();

            if (_epoch == ulong.MaxValue) _exhausted = true;
            else _epoch++;
        }
    }
}
