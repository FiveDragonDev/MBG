using MBG.Engine.Ecs.Access;
using MBG.Engine.Timing.Ticks;

namespace MBG.Engine.Scheduling.Systems
{
    /// <summary>A read-only live world view and an immutable frame clock snapshot.</summary>
    public readonly struct FrameSystemContext
    {
        public ReadOnlyWorld World { get; }
        public ClockSnapshot Time { get; }

        public FrameSystemContext(ReadOnlyWorld world, in ClockSnapshot time)
        {
            World = world;
            Time = time;
        }
    }
}
