using MBG.Core.Mathematics.Vectors;
using MBG.Engine.Runtime;
using MBG.Game.Base.Systems;
using MBG.Game.Physics.Systems;

namespace MBG.Game.Physics
{
    public static class PhysicsBuilderExtensions
    {
        /// <summary>Registers gravity in meters per second squared, followed by movement.
        /// Register other velocity-changing systems before this pair and presentation systems after it.</summary>
        public static SimulationHostBuilder AddPhysics(this SimulationHostBuilder builder, Vec2Fix32 gravity)
        {
            ArgumentNullException.ThrowIfNull(builder);
            return builder
                .AddSystem(new GravitySystem(gravity))
                .AddSystem(new MovementSystem());
        }
    }
}
