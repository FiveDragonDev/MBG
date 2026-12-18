using System.Diagnostics;

namespace MBG.Engine.Timing.Sources
{
    public sealed class StopwatchTimeSource : ITimeSource
    {
        public TimeSpan Elapsed => _stopwatch.Elapsed;

        private readonly Stopwatch _stopwatch;

        public StopwatchTimeSource() => _stopwatch = new();

        public void Start() => _stopwatch.Start();
        public void Stop() => _stopwatch.Stop();
        public void Reset() => _stopwatch.Reset();
    }
}
