using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Normalized;

namespace MBG.Engine.Timing.Ticks
{
    /// <summary>Immutable presentation time. Durations are Q32.32 seconds.</summary>
    public readonly struct FrameTime
    {
        public Fixed64 FrameDeltaTime { get; }
        public Fixed64 InterpolationAlpha { get; }
        /// <summary>Compact interpolation weight for vector and angle presentation APIs.</summary>
        public Norm16 InterpolationWeight => Norm16.FromFixed64(InterpolationAlpha);
        public TickTime SimulationTime { get; }

        public FrameTime(Fixed64 frameDeltaTime, Fixed64 interpolationAlpha, in TickTime simulationTime)
        {
            if (interpolationAlpha < Fixed64.Zero || interpolationAlpha > Fixed64.One)
                throw new ArgumentOutOfRangeException(nameof(interpolationAlpha));
            FrameDeltaTime = frameDeltaTime;
            InterpolationAlpha = interpolationAlpha;
            SimulationTime = simulationTime;
        }
    }
}
