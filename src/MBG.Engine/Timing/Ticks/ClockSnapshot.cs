namespace MBG.Engine.Timing.Ticks
{
    public readonly struct ClockSnapshot
    {
        public TickContext Current { get; }

        public ClockSnapshot(in TickContext current) => Current = current;
    }
}
