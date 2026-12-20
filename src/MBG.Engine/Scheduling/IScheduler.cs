using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Ticks;

namespace MBG.Engine.Scheduling
{
    public interface IScheduler
    {
        void AddTickSystem(ITickSystem system);
        void AddFrameSystem(IFrameSystem system);

        void RunTick(in TickContext ctx);
        void RunFrame(in ClockSnapshot clock);
    }
}
