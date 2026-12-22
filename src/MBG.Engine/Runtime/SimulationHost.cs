using MBG.Engine.Scheduling;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;
using MBG.Engine.Ecs;

namespace MBG.Engine.Runtime
{
    /// <summary>Coordinates fixed simulation ticks and per-frame system updates.</summary>
    public sealed class SimulationHost
    {
        public World World { get; }

        public IClock Clock => _clock;
        public TickRate Rate => _clock.Rate;

        private readonly SimulationPolicy _police;

        private readonly SimulationClock _clock;
        private readonly IScheduler _scheduler;

        private bool _updating;

        public SimulationHost(SimulationPolicy police, TickRate rate, ITimeSource source, IScheduler scheduler) :
            this(new World(), police, rate, source, scheduler) { }

        public SimulationHost(World world, SimulationPolicy police, TickRate rate, ITimeSource source, IScheduler scheduler)
        {
            ArgumentNullException.ThrowIfNull(world);
            ArgumentNullException.ThrowIfNull(police);
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(scheduler);

            World = world;
            _police = police;
            _clock = new(rate, source);
            _scheduler = scheduler;
        }

        /// <summary>Advances the simulation when active, then runs frame systems.</summary>
        public void Update()
        {
            if (_updating) throw new InvalidOperationException("SimulationHost.Update cannot be reentered.");
            World.Execution.EnsureStructuralAccess();
            _updating = true;

            try
            {
                // if (!_police.IsSimulationPaused)
                {
                    _clock.AdvanceClamped(_police.MaxTicksPerFrame);

                    while (_clock.TryStep(out var ctx))
                        _scheduler.RunTick(World, ctx);
                }

                var snapshot = _clock.GetSnapshot();
                _scheduler.RunFrame(World, snapshot);
            }
            finally
            {
                _updating = false;
            }
        }
    }
}
