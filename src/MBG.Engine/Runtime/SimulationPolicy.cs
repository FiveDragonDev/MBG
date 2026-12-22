namespace MBG.Engine.Runtime
{
    /// <summary>Limits total simulation steps per update, including previously queued steps.</summary>
    public sealed class SimulationPolicy
    {
        public int MaxTicksPerFrame { get; set; } = 5;
    }
}
