using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Ticks;

namespace MBG.Engine.Scheduling
{
    /// <summary>For testing</summary>
    public sealed class SequentialScheduler : IScheduler
    {
        private readonly List<ITickSystem> _tickSystems = [];
        private readonly List<IFrameSystem> _frameSystems = [];

        public void AddTickSystem(ITickSystem system)
        {
            ArgumentNullException.ThrowIfNull(system);
            _tickSystems.Add(system);
        }
        public void AddFrameSystem(IFrameSystem system)
        {
            ArgumentNullException.ThrowIfNull(system);
            _frameSystems.Add(system);
        }

        public void RunTick(in TickContext ctx)
        {
            foreach (var system in _tickSystems) system.Tick(ctx);
        }
        public void RunFrame(in ClockSnapshot clock)
        {
            foreach (var system in _frameSystems) system.Frame(clock);
        }
    }
}
