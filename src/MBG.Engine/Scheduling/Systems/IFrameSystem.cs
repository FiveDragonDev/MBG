using MBG.Engine.Timing.Ticks;

namespace MBG.Engine.Scheduling.Systems
{
    /// <summary>A system updated once per frame with access to the current clock.</summary>
    public interface IFrameSystem : ISystem
    {
        void Frame(in ClockSnapshot clock);
    }
}
