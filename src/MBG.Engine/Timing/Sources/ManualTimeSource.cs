namespace MBG.Engine.Timing.Sources
{
    public sealed class ManualTimeSource : ITimeSource
    {
        public TimeSpan Elapsed { get; set; }

        public void Advance(TimeSpan by) => Elapsed += by;
    }
}
