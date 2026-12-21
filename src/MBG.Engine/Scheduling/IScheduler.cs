using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Ticks;
using MBG.Engine.Ecs;

namespace MBG.Engine.Scheduling
{
    public interface IScheduler
    {
        void AddTickSystem(ITickSystem system);
        void AddFrameSystem(IFrameSystem system);

        /// <summary>Owns the world's system phase, command cleanup and ordered playback barrier.</summary>
        void RunTick(World world, in TickContext ctx);

        /// <summary>Runs frame systems inside the world's system phase.</summary>
        void RunFrame(World world, in ClockSnapshot clock);
    }
}
