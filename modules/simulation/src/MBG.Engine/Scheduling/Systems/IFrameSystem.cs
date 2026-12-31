namespace MBG.Engine.Scheduling.Systems
{
    /// <summary>Runs in registration order after all ticks and playback complete,
    /// with a read-only world and an immutable frame-time snapshot.
    /// Tick or playback failure skips the frame phase; a frame callback failure skips later frame systems.</summary>
    public interface IFrameSystem : IGameSystem
    {
        void Frame(in FrameSystemContext context);
    }
}
