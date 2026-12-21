using MBG.Engine.Timing.Ticks;
using MBG.Engine.Ecs.Commands;
using MBG.Engine.Ecs.Access;
using MBG.Engine.Ecs.Commands.Deferred;

namespace MBG.Engine.Scheduling.Systems
{
    /// <summary>A system updated once for each simulation tick. Commands belong to this
    /// registration; resolver exposes all creation results from the preceding tick's playback.</summary>
    public interface ITickSystem
    {
        void Tick(ReadOnlyWorld world, WorldAccess access, in TickContext ctx, CommandWriter commands, DeferredEntityResolver resolver);
    }
}
