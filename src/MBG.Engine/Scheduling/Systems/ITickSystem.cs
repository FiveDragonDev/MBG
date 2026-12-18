using MBG.Engine.Timing.Ticks;

namespace MBG.Engine.Scheduling.Systems
{
    public interface ITickSystem : ISystem
    {
        void Tick(in TickContext ctx);
    }
}
