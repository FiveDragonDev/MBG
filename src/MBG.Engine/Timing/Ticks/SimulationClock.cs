using MBG.Core.Mathematics.FixedPoint;
using MBG.Engine.Timing.Sources;

namespace MBG.Engine.Timing.Ticks
{
    /// <summary>Accumulates elapsed time and exposes it as fixed-duration simulation ticks.</summary>
    public sealed class SimulationClock : IClock
    {
        public TickRate Rate => _rate;
        public TickContext Current => new(_tick, _rate.DeltaTime, Alpha);

        private Fixed64 Alpha
        {
            get
            {
                var frac = _accumulator / _rate.DeltaTime;
                if (frac < Fixed64.Zero) return Fixed64.Zero;
                if (frac > Fixed64.One) return Fixed64.One;
                return frac;
            }
        }

        private readonly TickRate _rate;
        private readonly ITimeSource _source;

        private TimeSpan _lastReal;
        private Fixed64 _accumulator;
        private ulong _pendingTicks;
        private ulong _tick;

        public SimulationClock(TickRate rate, ITimeSource source)
        {
            ArgumentNullException.ThrowIfNull(source);

            _rate = rate;
            _source = source;
            _lastReal = source.Elapsed;
        }

        public ClockSnapshot GetSnapshot() => new(Current);

        public int Advance()
        {
            var now = _source.Elapsed;
            var realDelta = now - _lastReal;
            _lastReal = now;

            if (realDelta <= TimeSpan.Zero) return 0;

            _accumulator += Fixed64.FromTimeSpan(realDelta);

            int count = 0;
            while (_accumulator >= _rate.DeltaTime)
            {
                _accumulator -= _rate.DeltaTime;
                count++;
            }

            _pendingTicks += (ulong)count;
            
            return count;
        }

        public bool TryStep(out TickContext context)
        {
            if (_pendingTicks == 0)
            {
                context = default;
                return false;
            }

            _pendingTicks--;
            _tick++;
            context = new(_tick, _rate.DeltaTime, Alpha);
            return true;
        }

        public int AdvanceClamped(int maxTicksPerFrame)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxTicksPerFrame);

            var wanted = Advance();
            if (wanted <= maxTicksPerFrame) return wanted;

            _pendingTicks -= (ulong)(wanted - maxTicksPerFrame);
            return maxTicksPerFrame;
        }
    }
}
