using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Ticks;
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Commands;

namespace MBG.Engine.Scheduling
{
    /// <summary>Runs systems in registration order. The host owns the playback barrier.</summary>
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

        public void RunTick(ReadOnlyWorld world, WorldAccess access, in TickContext ctx, CommandBuffer commands)
        {
            foreach (var system in _tickSystems)
                system.Tick(world, access, ctx, commands);
        }
        public void RunFrame(ReadOnlyWorld world, in ClockSnapshot clock)
        {
            foreach (var system in _frameSystems)
                system.Frame(world, clock);
        }
    }
}
