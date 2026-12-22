using MBG.Core.Mathematics.FixedPoint;

namespace MBG.Engine.Timing.Ticks
{
    /// <summary>Fixed-step simulation time in Q32.32 seconds.</summary>
    public readonly struct TickTime
    {
        public ulong Tick { get; }
        public Fixed64 DeltaTime { get; }
        public Fixed64 Elapsed { get; }

        public TickTime(ulong tick, Fixed64 deltaTime)
        {
            Tick = tick;
            DeltaTime = deltaTime;

            Int128 elapsedRaw = (Int128)deltaTime.Raw * tick;

            if (elapsedRaw < long.MinValue || elapsedRaw > long.MaxValue)
                throw new OverflowException("TickTime.Elapsed is outside the Fixed64 (Q32.32 seconds) range.");
            
            Elapsed = Fixed64.FromRaw((long)elapsedRaw);
        }
    }
}
