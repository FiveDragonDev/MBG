using MBG.Engine.Ecs;
using MBG.Engine.Scheduling;
using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;

namespace MBG.Engine.Runtime
{
    /// <summary>Single-use session builder. Ownership transfers only on successful Build.
    /// Failed builds neither initialize nor dispose systems and may be retried.</summary>
    public sealed class SimulationHostBuilder
    {
        private World? _world;
        private ITimeSource? _source;
        private TickRate _rate = TickRate.Default;
        private SimulationPolicy _policy = new();

        private readonly List<IGameSystem> _systems = [];
        
        private bool _built;

        public SimulationHostBuilder WithWorld(World world)
        {
            EnsureAvailable();
            ArgumentNullException.ThrowIfNull(world);
            _world = world;
            return this;
        }

        public SimulationHostBuilder WithTickRate(int ticksPerSecond)
        {
            EnsureAvailable();
            _rate = new(ticksPerSecond);
            return this;
        }

        /// <summary>Uses the source as-is, without starting or resetting it.</summary>
        public SimulationHostBuilder WithTimeSource(ITimeSource source)
        {
            EnsureAvailable();
            ArgumentNullException.ThrowIfNull(source);
            _source = source;
            return this;
        }

        /// <summary>Uses the supplied policy, including later changes to its budget.</summary>
        public SimulationHostBuilder WithPolicy(SimulationPolicy policy)
        {
            EnsureAvailable();
            ArgumentNullException.ThrowIfNull(policy);
            _policy = policy;
            return this;
        }

        /// <summary>Registers both supported phases in insertion order, by object identity.</summary>
        public SimulationHostBuilder AddSystem(IGameSystem system)
        {
            EnsureAvailable();
            ArgumentNullException.ThrowIfNull(system);

            if (system is not ITickSystem && system is not IFrameSystem)
                throw new ArgumentException("A system must implement ITickSystem or IFrameSystem.", nameof(system));
            
            if (_systems.Any(item => ReferenceEquals(item, system)))
                throw new ArgumentException("The system is already registered.", nameof(system));
            
            _systems.Add(system);
            return this;
        }

        /// <summary>Assembles a host without initializing it. On success the host owns
        /// every registered system and this builder rejects all further use.</summary>
        public SimulationHost Build()
        {
            EnsureAvailable();
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(_policy.MaxTicksPerFrame);
            
            SequentialScheduler scheduler = new();
            
            foreach (var system in _systems)
            {
                if (system is ITickSystem tick) scheduler.AddTickSystem(tick);
                if (system is IFrameSystem frame) scheduler.AddFrameSystem(frame);
            }

            var source = _source;
            if (source is null)
            {
                StopwatchTimeSource stopwatch = new();
                stopwatch.Start();
                source = stopwatch;
            }
            
            SimulationHost host = new(_world ?? new(), _policy, _rate, source, scheduler);
            
            _built = true;
            _systems.Clear();
            return host;
        }

        private void EnsureAvailable()
        {
            if (_built) throw new InvalidOperationException("This builder has already built a session.");
        }
    }
}
