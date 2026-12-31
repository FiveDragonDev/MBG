using MBG.Core.Mathematics.FixedPoint;

namespace MBG.Engine.Timing.Ticks
{
    /// <summary>Defines the fixed tick frequency and duration.</summary>
    public readonly struct TickRate
    {
        public static readonly TickRate Default = new(50);

        public int TicksPerSecond { get; }
        public Fixed64 DeltaTime { get; }
        public double DeltaTimeAsDouble { get; }

        public TickRate(int ticksPerSecond)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ticksPerSecond);

            TicksPerSecond = ticksPerSecond;
            DeltaTime = Fixed64.One / Fixed64.FromInt64(ticksPerSecond);
            DeltaTimeAsDouble = 1.0 / ticksPerSecond;
        }
    }
}
