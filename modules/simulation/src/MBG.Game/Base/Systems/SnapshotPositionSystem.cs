using MBG.Core.Mathematics.Vectors;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Scheduling.Systems;
using MBG.Game.Base.Components;
using System.Runtime.InteropServices;

namespace MBG.Game.Base.Systems
{
    public sealed class SnapshotPositionSystem : ITickSystem
    {
        public static readonly QueryDescription Tracked = QueryDescription.Create()
            .WithAll<Position>()
            .WithAll<PreviousPosition>()
            .Build();

        public void Tick(in TickSystemContext ctx)
        {
            foreach (var chunk in ctx.World.Query(Tracked))
            {
                var current = MemoryMarshal.Cast<Position, Vec2Fix32>(chunk.Read<Position>());
                var previous = MemoryMarshal.Cast<PreviousPosition, Vec2Fix32>(chunk.Write<PreviousPosition>());

                current.CopyTo(previous);
            }
        }
    }
}
