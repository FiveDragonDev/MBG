using MBG.Engine.Entities;

namespace MBG.Engine.Ecs.Commands
{
    /// <summary>Shared creation results. Expires after all systems finish the next tick,
    /// including when that tick fails. Handles may have been destroyed; check IsAlive separately.</summary>
    public readonly struct DeferredEntityResolver
    {
        private readonly DeferredEntityResults? _results;
        internal DeferredEntityResolver(DeferredEntityResults results) => _results = results;

        public bool TryResolve(DeferredEntity deferred, out EntityHandle entity)
        {
            entity = default;
            return _results is not null && _results.Entities.TryGetValue(deferred, out entity);
        }
    }

    internal sealed class DeferredEntityResults
    {
        internal readonly Dictionary<DeferredEntity, EntityHandle> Entities = [];
    }
}
