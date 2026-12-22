namespace MBG.Engine.Scheduling.Systems
{
    /// <summary>A system updated once per frame with access to the current clock.</summary>
    public interface IFrameSystem : IGameSystem
    {
        void Frame(in FrameSystemContext context);
    }
}
