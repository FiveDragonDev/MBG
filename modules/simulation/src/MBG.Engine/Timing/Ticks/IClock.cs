namespace MBG.Engine.Timing.Ticks
{
    public interface IClock
    {
        TickTime Current { get; }

        FrameTime GetSnapshot();
    }
}
