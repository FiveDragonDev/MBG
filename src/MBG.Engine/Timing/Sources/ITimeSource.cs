namespace MBG.Engine.Timing.Sources
{
    public interface ITimeSource
    {
        TimeSpan Elapsed { get; }
    }
}
