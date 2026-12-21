using MBG.Engine.Timing.Ticks;
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Commands;

namespace MBG.Engine.Scheduling.Systems
{
    /// <summary>A system updated once for each simulation tick.</summary>
    public interface ITickSystem
    {
        void Tick(ReadOnlyWorld world, WorldAccess access, in TickContext ctx, CommandBuffer commands);
    }
}
