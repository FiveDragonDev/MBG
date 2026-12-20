using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Ticks;

namespace MBG.Engine.Scheduling
{
    public interface IScheduler
    {
        void Add(ISystem system);

        void RunTick(in TickContext ctx);
        void RunFrame(in ClockSnapshot clock);
    }
}
