using MBG.Engine.Scheduling;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;
using MBG.Engine.Ecs;
using MBG.Engine.Scheduling.Systems;

namespace MBG.Engine.Runtime
{
    /// <summary>Owns the scheduler and its systems for one session and one world.
    /// Dispose never clears the world or disposes injected services. Single-threaded.</summary>
    public sealed class SimulationHost : IDisposable
    {
        public static SimulationHostBuilder CreateBuilder() => new();

        public World World { get; }

        public IClock Clock => _clock;
        public TickRate Rate => _clock.Rate;

        private readonly SimulationPolicy _policy;

        private readonly SimulationClock _clock;
        private readonly IScheduler _scheduler;

        private readonly IReadOnlyList<IGameSystem> _systems;
        private enum State { Created, Initializing, Ready, Failed, Disposed }
        private State _state;
        private bool _busy;
        private bool _released;

        public SimulationHost(SimulationPolicy policy, TickRate rate, ITimeSource source, IScheduler scheduler) :
            this(new World(), policy, rate, source, scheduler) { }

        public SimulationHost(World world, SimulationPolicy policy, TickRate rate, ITimeSource source, IScheduler scheduler)
        {
            ArgumentNullException.ThrowIfNull(world);
            ArgumentNullException.ThrowIfNull(policy);
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(scheduler);

            World = world;
            _policy = policy;
            _clock = new(rate, source);
            _scheduler = scheduler;
            _systems = scheduler.Attach(world);
        }

        /// <summary>Initializes distinct instances in first-registration order, once.
        /// Failure releases all instances; cleanup errors are aggregated after the original error.</summary>
        public void Initialize()
        {
            EnsureIdle();
            EnsureUsable();
            if (_state == State.Ready) return;
            World.Execution.EnsureStructuralAccess();
            _busy = true;
            try { InitializeCore(); }
            finally { _busy = false; }
        }

        private void InitializeCore()
        {
            if (_state == State.Ready) return;
            _scheduler.CloseRegistration();
            _state = State.Initializing;
            int initialized = 0;
            try
            {
                World.Execution.BeginSystems();
                try
                {
                    SystemInitializationContext context = new(World);
                    foreach (var system in _systems)
                    {
                        system.Initialize(in context);
                        initialized++;
                    }
                }
                finally { World.Execution.EndSystems(); }
                _state = State.Ready;
            }
            catch (Exception error)
            {
                _state = State.Failed;
                var cleanup = ReleaseSystems(initialized);
                if (cleanup.Count != 0)
                    throw new AggregateException("System initialization and cleanup failed.", new[] { error }.Concat(cleanup));
                throw;
            }
        }

        /// <summary>Releases owned instances once in reverse order, also before Initialize.
        /// All disposal errors are reported after every system has been attempted.</summary>
        public void Dispose()
        {
            EnsureIdle();
            if (_state == State.Disposed) return;
            World.Execution.EnsureStructuralAccess();
            _busy = true;
            try
            {
                _scheduler.CloseRegistration();
                _state = State.Disposed;
                var errors = ReleaseSystems(_systems.Count);
                if (errors.Count != 0) throw new AggregateException("System disposal failed.", errors);
            }
            finally { _busy = false; }
        }

        private List<Exception> ReleaseSystems(int initialized)
        {
            List<Exception> errors = [];
            if (_released) return errors;
            _released = true;
            // Unwind successful initialization, then remaining constructor resources.
            for (int i = initialized - 1; i >= 0; i--) Release(_systems[i]);
            for (int i = _systems.Count - 1; i >= initialized; i--) Release(_systems[i]);
            _scheduler.Clear();
            return errors;

            void Release(IGameSystem system)
            {
                try { system.Dispose(); }
                catch (Exception error) { errors.Add(error); }
            }
        }

        private void EnsureIdle()
        {
            if (_busy) throw new InvalidOperationException("SimulationHost lifecycle and update cannot be reentered.");
        }

        private void EnsureUsable()
        {
            ObjectDisposedException.ThrowIf(_state == State.Disposed, this);
            if (_state == State.Failed) throw new InvalidOperationException("System initialization failed; this session cannot run.");
        }

        /// <summary>Advances the simulation within the frame budget, then runs frame systems.
        /// Samples time once after initialization; the first delta starts at construction.
        /// Tick/playback/frame failures retain the accepted sample and consumed steps.
        /// The next update measures only new time; pending steps share its budget.</summary>
        public void Update()
        {
            EnsureIdle();
            EnsureUsable();
            World.Execution.EnsureStructuralAccess();
            _busy = true;

            try
            {
                InitializeCore();
                _clock.AdvanceClamped(_policy.MaxTicksPerFrame);

                while (_clock.TryStep(out var ctx))
                    _scheduler.RunTick(ctx);

                var snapshot = _clock.GetSnapshot();
                _scheduler.RunFrame(snapshot);
            }
            finally
            {
                _busy = false;
            }
        }
    }
}
