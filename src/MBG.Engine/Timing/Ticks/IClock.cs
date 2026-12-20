namespace MBG.Engine.Timing.Ticks
{
    public interface IClock
    {
        TickContext Current { get; }

        public ClockSnapshot GetSnapshot();
    }
}
