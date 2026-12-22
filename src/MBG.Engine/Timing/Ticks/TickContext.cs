using MBG.Core.Mathematics.FixedPoint;

namespace MBG.Engine.Timing.Ticks
{
    /// <summary>Timing data for one simulation tick, including the interpolation remainder.</summary>
    public readonly struct TickContext
    {
        public ulong Tick { get; }
        public Fixed64 DeltaTime { get; }
        public Fixed64 Alpha { get; }
        public Fixed64 Elapsed { get; }

        public TickContext(ulong tick, Fixed64 deltaTime, Fixed64 alpha)
        {
            Tick = tick;
            DeltaTime = deltaTime;
            Alpha = alpha;

            Int128 elapsedRaw = (Int128)deltaTime.Raw * tick;
            if (elapsedRaw < long.MinValue || elapsedRaw > long.MaxValue)
                throw new OverflowException("TickContext.Elapsed is outside the Fixed64 (Q32.32 seconds) range.");
            Elapsed = Fixed64.FromRaw((long)elapsedRaw);
        }
    }
}
