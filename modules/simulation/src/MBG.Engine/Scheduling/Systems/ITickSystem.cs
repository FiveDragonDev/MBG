namespace MBG.Engine.Scheduling.Systems
{
    /// <summary>A system updated once for each simulation tick. Commands belong to this
    /// registration; resolver exposes all creation results from the preceding tick's playback.</summary>
    public interface ITickSystem : IGameSystem
    {
        void Tick(in TickSystemContext context);
    }
}
