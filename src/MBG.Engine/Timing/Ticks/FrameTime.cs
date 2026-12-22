using MBG.Core.Mathematics.FixedPoint;

namespace MBG.Engine.Timing.Ticks
{
    /// <summary>Immutable presentation time. Durations are Q32.32 seconds.</summary>
    public readonly struct FrameTime
    {
        public Fixed64 FrameDeltaTime { get; }
        public Fixed64 InterpolationAlpha { get; }
        public TickTime SimulationTime { get; }

        public FrameTime(Fixed64 frameDeltaTime, Fixed64 interpolationAlpha, in TickTime simulationTime)
        {
            FrameDeltaTime = frameDeltaTime;
            InterpolationAlpha = interpolationAlpha;
            SimulationTime = simulationTime;
        }
    }
}
