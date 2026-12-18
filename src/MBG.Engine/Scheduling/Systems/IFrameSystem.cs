using MBG.Engine.Timing.Ticks;

namespace MBG.Engine.Scheduling.Systems
{
    public interface IFrameSystem : ISystem
    {
        void Frame(in IClock clock);
    }
}
