using System.Runtime.CompilerServices;
using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Ticks;
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Commands;
using MBG.Engine.Ecs.Commands.Deferred;

namespace MBG.Engine.Scheduling
{
    /// <summary>Single-threaded registration-order execution, including the playback barrier.
    /// Each world has independent per-registration command buffers and creation results.</summary>
    public sealed class SequentialScheduler : IScheduler
    {
        private sealed class State
        {
            internal readonly List<CommandBuffer> Buffers = [];
            internal DeferredEntityResults Results = new();
        }

        private readonly ConditionalWeakTable<World, State> _states = [];

        private readonly List<ITickSystem> _tickSystems = [];
        private readonly List<IFrameSystem> _frameSystems = [];

        private bool _running;

        public void AddTickSystem(ITickSystem system)
        {
            EnsureIdle();
            ArgumentNullException.ThrowIfNull(system);
            _tickSystems.Add(system);
        }

        public void AddFrameSystem(IFrameSystem system)
        {
            EnsureIdle();
            ArgumentNullException.ThrowIfNull(system);
            _frameSystems.Add(system);
        }

        public void RunTick(World world, in TickContext ctx)
        {
            EnsureIdle();
            ArgumentNullException.ThrowIfNull(world);

            world.Execution.BeginSystems();
            _running = true;

            State? state = null;

            try
            {
                try
                {
                    state = _states.GetOrCreateValue(world);
                    while (state.Buffers.Count < _tickSystems.Count) state.Buffers.Add(new(world));

                    var resolver = state.Results.Resolver;

                    for (int i = 0; i < _tickSystems.Count; i++)
                    {
                        TickSystemContext context = new(world.Access, ctx, state.Buffers[i].Writer, resolver);
                        _tickSystems[i].Tick(in context);
                    }
                }
                finally
                {
                    world.Execution.EndSystems();
                    state?.Results.Clear();
                }

                state.Results = new();
                foreach (var buffer in state.Buffers)
                {
                    try { buffer.Playback(); }
                    finally { buffer.CopyResultsTo(state.Results); }
                }
            }
            finally
            {
                // Discard any unplayed suffix after a system/playback failure.
                if (state is not null)
                    foreach (var buffer in state.Buffers)
                        buffer.Clear();

                _running = false;
            }
        }

        public void RunFrame(World world, in ClockSnapshot clock)
        {
            EnsureIdle();
            ArgumentNullException.ThrowIfNull(world);

            world.Execution.BeginSystems();
            _running = true;

            try
            {
                FrameSystemContext context = new(world.ReadOnly, clock);
                foreach (var system in _frameSystems)
                    system.Frame(in context);
            }
            finally
            {
                world.Execution.EndSystems();
                _running = false;
            }
        }

        private void EnsureIdle()
        {
            if (_running) throw new InvalidOperationException("Scheduler execution and registration cannot be reentered.");
        }
    }
}
