using MBG.Engine.Timing.Ticks;

namespace MBG.Engine.Scheduling.Systems
{
    /// <summary>A system updated once for each simulation tick.</summary>
    public interface ITickSystem : ISystem
    {
        void Tick(in TickContext ctx);
    }
}
