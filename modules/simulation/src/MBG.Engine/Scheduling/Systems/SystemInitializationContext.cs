using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Access;
using MBG.Engine.Ecs.Queries;

namespace MBG.Engine.Scheduling.Systems
{
    /// <summary>Initialization-time value access without structural operations or commands.</summary>
    public readonly struct SystemInitializationContext
    {
        private readonly World _world;
        public SystemWorld World => _world.Access;
        internal SystemInitializationContext(World world) => _world = world;

        /// <summary>Compiles and refreshes the world-local query cache without starting an iteration.</summary>
        public void PrepareQuery(QueryDescription description) => _world.GetQuery(description).Refresh();
    }
}
