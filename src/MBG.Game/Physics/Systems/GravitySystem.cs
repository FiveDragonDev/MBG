using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Scheduling.Systems;
using MBG.Game.Physics.Components;
using System.Runtime.InteropServices;

namespace MBG.Game.Physics.Systems
{
    /// <summary>Applies uniform acceleration to entities with RigidbodyTag and Velocity.</summary>
    public sealed class GravitySystem : ITickSystem
    {
        public static readonly QueryDescription Gravitational = QueryDescription.Create()
            .WithAll<RigidbodyTag>()
            .WithAll<Velocity>()
            .Build();

        public Vec2Fix32 Acceleration { get; }

        public GravitySystem(Vec2Fix32 acceleration) => Acceleration = acceleration;

        public void Tick(in TickSystemContext ctx)
        {
            var dt = ctx.Time.DeltaTime.ToFixed32();
            var gravityDelta = Acceleration * dt;

            foreach (var chunk in ctx.World.Query(Gravitational))
            {
                var vel = MemoryMarshal.Cast<Velocity, Vec2Fix32>(chunk.Write<Velocity>());
                Vec2Fix32Batch.Add(vel, gravityDelta, vel); // vel += g * dt
            }
        }
    }
}
