using MBG.Engine.Ecs.Access;
using MBG.Engine.Ecs.Commands;
using MBG.Engine.Ecs.Commands.Deferred;
using MBG.Engine.Timing.Ticks;

namespace MBG.Engine.Scheduling.Systems
{
    /// <summary>Live value access and fixed-tick time. Commands belong to this registration;<br />
    /// creation results belong to the preceding tick's playback. Do not retain writable access or commands outside Tick;<br />
    /// component refs expire on structural change.</summary>
    public readonly struct TickSystemContext
    {
        public SystemWorld World { get; }
        public TickContext Time { get; }
        public CommandWriter Commands { get; }
        public DeferredEntityResolver CreatedEntities { get; }

        public TickSystemContext(SystemWorld world, in TickContext time,
            CommandWriter commands, DeferredEntityResolver createdEntities)
        {
            World = world;
            Time = time;
            Commands = commands;
            CreatedEntities = createdEntities;
        }
    }
}
