using MBG.Engine.Ecs.Entities;

namespace MBG.Engine.Ecs.Commands.Deferred
{
    /// <summary>Shared creation results. Expires after all systems finish the next tick,
    /// including when that tick fails. Handles may have been destroyed; check IsAlive separately.</summary>
    public readonly struct DeferredEntityResolver
    {
        private readonly DeferredEntityResults? _results;
        private readonly ulong _epoch;

        internal DeferredEntityResolver(DeferredEntityResults results, ulong epoch)
        {
            _results = results;
            _epoch = epoch;
        }

        public bool TryResolve(DeferredEntity deferred, out EntityHandle entity)
        {
            entity = default;
            return _results is not null && _results.TryResolve(_epoch, deferred, out entity);
        }
    }
}
