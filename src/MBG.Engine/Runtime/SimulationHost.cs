using MBG.Engine.Scheduling;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;

namespace MBG.Engine.Runtime
{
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

        public void Update()
        {
            if (!_police.IsSimulationPaused)
            {
                _clock.AdvanceClamped(_police.MaxTicksPerFrame);

                while (_clock.TryStep(out var ctx)) _scheduler.RunTick(ctx);
            }

            _scheduler.RunFrame(_clock);
        }
    }
}
