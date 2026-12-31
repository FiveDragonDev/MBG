using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Commands;
using MBG.Engine.Ecs.Commands.Deferred;
using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Ticks;

namespace MBG.Engine.Scheduling
{
    /// <summary>Registration-order execution for exactly one host and world.
    /// Registration transfers ownership to that session. Never share instances across sessions.</summary>
    public sealed class SequentialScheduler : IScheduler
    {
        private readonly List<IGameSystem> _systems = [];
        private readonly List<ITickSystem> _tickSystems = [];
        private readonly List<IFrameSystem> _frameSystems = [];
        private readonly List<CommandBuffer> _buffers = [];
        private readonly DeferredEntityResults _results = new();
        private World? _world;
        private bool _registrationClosed;

        public void AddTickSystem(ITickSystem system)
        {
            EnsureRegistration(system, _tickSystems);
            _tickSystems.Add(system);
            AddOwned(system);
        }

        public void AddFrameSystem(IFrameSystem system)
        {
            EnsureRegistration(system, _frameSystems);
            _frameSystems.Add(system);
            AddOwned(system);
        }

        IReadOnlyList<IGameSystem> IScheduler.Attach(World world)
        {
            if (_world is not null) throw new InvalidOperationException("The scheduler already belongs to a session.");
            _world = world;
            return _systems.AsReadOnly();
        }

        void IScheduler.CloseRegistration() => _registrationClosed = true;

        void IScheduler.RunTick(in TickTime ctx)
        {
            var world = _world!;
            world.Execution.BeginSystems();
            try
            {
                try
                {
                    while (_buffers.Count < _tickSystems.Count) _buffers.Add(new(world));
                    var resolver = _results.Resolver;
                    for (int i = 0; i < _tickSystems.Count; i++)
                    {
                        TickSystemContext context = new(world.Access, ctx, _buffers[i].Writer, resolver);
                        _tickSystems[i].Tick(in context);
                    }
                }
                finally
                {
                    world.Execution.EndSystems();
                    _results.Clear();
                }
                foreach (var buffer in _buffers)
                {
                    try { buffer.Playback(); }
                    finally { buffer.CopyResultsTo(_results); }
                }
            }
            finally
            {
                foreach (var buffer in _buffers) buffer.Clear();
            }
        }

        void IScheduler.RunFrame(in FrameTime clock)
        {
            var world = _world!;
            world.Execution.BeginSystems();
            try
            {
                FrameSystemContext context = new(world.ReadOnly, clock);
                foreach (var system in _frameSystems) system.Frame(in context);
            }
            finally { world.Execution.EndSystems(); }
        }

        void IScheduler.Clear()
        {
            foreach (var buffer in _buffers) buffer.Clear();
            _results.Clear();
            _buffers.Clear();
            _tickSystems.Clear();
            _frameSystems.Clear();
            _systems.Clear();
        }

        private void EnsureRegistration<T>(T system, List<T> phase) where T : IGameSystem
        {
            if (_registrationClosed) throw new InvalidOperationException("System registration is closed.");
            ArgumentNullException.ThrowIfNull(system);
            if (phase.Any(item => ReferenceEquals(item, system)))
                throw new ArgumentException("The system is already registered in this phase.", nameof(system));
        }

        private void AddOwned(IGameSystem system)
        {
            if (!_systems.Any(item => ReferenceEquals(item, system))) _systems.Add(system);
        }
    }
}
