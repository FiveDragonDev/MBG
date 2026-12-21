using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Ticks;
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Commands;

namespace MBG.Engine.Scheduling
{
    public interface IScheduler
    {
        void AddTickSystem(ITickSystem system);
        void AddFrameSystem(IFrameSystem system);

        void RunTick(ReadOnlyWorld world, WorldAccess access, in TickContext ctx, CommandBuffer commands);
        void RunFrame(ReadOnlyWorld world, in ClockSnapshot clock);
    }
}
