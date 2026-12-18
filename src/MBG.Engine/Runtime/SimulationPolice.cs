using MBG.Core.Mathematics.FixedPoint;

namespace MBG.Engine.Runtime
{
    public sealed class SimulationPolice
    {
        public Fixed64 TimeScale { get; set; } = Fixed64.One;
        public bool IsSimulationPaused { get; set; }
        public int MaxTicksPerFrame { get; set; } = 5;
        public bool DropExcessTicks { get; set; } = true;
    }
}
