using MBG.Engine.Scheduling;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;

namespace MBG.Engine.Runtime
{
    /// <summary>Coordinates fixed simulation ticks and per-frame system updates.</summary>
    public sealed class SimulationHost
    {
        public IClock Clock => _clock;
        public TickRate Rate => _clock.Rate;

        private readonly SimulationClock _clock;
        private readonly SimulationPolice _police;
        private readonly IScheduler _scheduler;

        public SimulationHost(SimulationPolice police, TickRate rate, ITimeSource source, IScheduler scheduler)
        {
            ArgumentNullException.ThrowIfNull(police);
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(scheduler);

            _police = police;
            _clock = new(rate, source);
            _scheduler = scheduler;
        }

        /// <summary>Advances the simulation when active, then runs frame systems.</summary>
        public void Update()
        {
            if (!_police.IsSimulationPaused)
            {
                _clock.AdvanceClamped(_police.MaxTicksPerFrame);

                while (_clock.TryStep(out var ctx)) _scheduler.RunTick(ctx);
            }

            var snapshort = _clock.GetSnapshot();
            _scheduler.RunFrame(snapshort);
        }
    }
}
