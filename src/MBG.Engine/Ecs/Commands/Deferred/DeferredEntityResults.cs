using MBG.Engine.Ecs.Entities;

namespace MBG.Engine.Ecs.Commands.Deferred
{
    /// <summary>Creation results shared across registrations for one tick.</summary>
    internal sealed class DeferredEntityResults
    {
        private readonly Dictionary<DeferredEntity, EntityHandle> _entities = [];

        public DeferredEntityResolver Resolver => new(this);

        public void Add(DeferredEntity deferred, EntityHandle entity) => _entities.Add(deferred, entity);
        public bool TryResolve(DeferredEntity deferred, out EntityHandle entity) => _entities.TryGetValue(deferred, out entity);
        public void Clear() => _entities.Clear();
    }
}
