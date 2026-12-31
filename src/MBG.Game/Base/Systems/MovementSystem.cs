using MBG.Core.Mathematics.Batch;
using MBG.Core.Mathematics.Vectors;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Scheduling.Systems;
using MBG.Game.Base.Components;
using MBG.Game.Physics.Components;
using System.Runtime.InteropServices;

namespace MBG.Game.Base.Systems
{
    /// <summary>Integrates position from velocity. Register after systems that update velocity.</summary>
    public sealed class MovementSystem : ITickSystem
    {
        public static readonly QueryDescription Moving = QueryDescription.Create()
            .WithAll<Position>()
            .WithAll<Velocity>()
            .Build();

        public void Tick(in TickSystemContext ctx)
        {
            var dt = ctx.Time.DeltaTime.ToFixed32();

            foreach (var chunk in ctx.World.Query(Moving))
            {
                var pos = MemoryMarshal.Cast<Position, Vec2Fix32>(chunk.Write<Position>());
                var vel = MemoryMarshal.Cast<Velocity, Vec2Fix32>(chunk.Read<Velocity>());

                Vec2Fix32Batch.AddScaled(pos, vel, dt, pos); // pos += vel * dt
            }
        }
    }
}
