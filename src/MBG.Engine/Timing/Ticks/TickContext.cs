using MBG.Core.Mathematics.FixedPoint;

namespace MBG.Engine.Timing.Ticks
{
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
            Elapsed = deltaTime * Fixed64.FromUInt64(tick);
        }
    }
}
