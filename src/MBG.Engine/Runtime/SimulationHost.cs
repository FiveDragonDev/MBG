using MBG.Engine.Scheduling;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Commands;

namespace MBG.Engine.Runtime
{
    /// <summary>Coordinates fixed simulation ticks and per-frame system updates.</summary>
    public sealed class SimulationHost
    {
        public World World { get; }

        public IClock Clock => _clock;
        public TickRate Rate => _clock.Rate;

        private readonly SimulationPolice _police;

        private readonly SimulationClock _clock;
        private readonly IScheduler _scheduler;

        private readonly CommandBuffer _commands;

        private bool _updating;

        public SimulationHost(SimulationPolice police, TickRate rate, ITimeSource source, IScheduler scheduler) :
            this(new World(), police, rate, source, scheduler)
        { }

        public SimulationHost(World world, SimulationPolice police, TickRate rate, ITimeSource source, IScheduler scheduler)
        {
            ArgumentNullException.ThrowIfNull(world);
            ArgumentNullException.ThrowIfNull(police);
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(scheduler);

            World = world;
            _police = police;
            _clock = new(rate, source);
            _scheduler = scheduler;
            _commands = new(world);
        }

        /// <summary>Advances the simulation when active, then runs frame systems.</summary>
        public void Update()
        {
            if (_updating) throw new InvalidOperationException("SimulationHost.Update cannot be reentered.");
            _updating = true;

            try
            {
                if (!_police.IsSimulationPaused)
                {
                    _clock.AdvanceClamped(_police.MaxTicksPerFrame);

                    while (_clock.TryStep(out var ctx))
                    {
                        _commands.Clear();
                        World.BeginSystems();

                        try
                        {
                            _scheduler.RunTick(World.ReadOnly, World.Access, ctx, _commands);
                        }
                        catch
                        {
                            _commands.Clear();
                            throw;
                        }
                        finally
                        {
                            World.EndSystems();
                        }

                        _commands.Playback();
                    }
                }

                var snapshot = _clock.GetSnapshot();
                World.BeginSystems();

                try { _scheduler.RunFrame(World.ReadOnly, snapshot); }
                finally { World.EndSystems(); }
            }
            finally
            {
                _updating = false;
            }
        }
    }
}
