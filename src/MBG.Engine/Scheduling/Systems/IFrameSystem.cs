using MBG.Engine.Timing.Ticks;
using MBG.Engine.Ecs;

namespace MBG.Engine.Scheduling.Systems
{
    /// <summary>A system updated once per frame with access to the current clock.</summary>
    public interface IFrameSystem
    {
        void Frame(ReadOnlyWorld world, in ClockSnapshot clock);
    }
}
