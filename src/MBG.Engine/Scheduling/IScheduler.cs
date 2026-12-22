using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Ticks;
using MBG.Engine.Ecs;

namespace MBG.Engine.Scheduling
{
    /// <summary>Session-owned registration policy. Execution is internal and driven by SimulationHost.</summary>
    public interface IScheduler
    {
        /// <summary>Transfers ownership to the session. Instances must not be shared across sessions.</summary>
        void AddTickSystem(ITickSystem system);
        /// <summary>Transfers ownership to the session; dual-phase instances are owned once.</summary>
        void AddFrameSystem(IFrameSystem system);

        internal IReadOnlyList<IGameSystem> Attach(World world);

        internal void CloseRegistration();
        
        internal void RunTick(in TickTime ctx);
        internal void RunFrame(in FrameTime clock);
        
        internal void Clear();
    }
}
