using MBG.Core.Mathematics.FixedPoint;
using MBG.Engine.Timing.Sources;

namespace MBG.Engine.Timing.Ticks
{
    /// <summary>Accumulates elapsed time and exposes it as fixed-duration simulation ticks.</summary>
    public sealed class SimulationClock : IClock
    {
        public TickRate Rate => _rate;
        public TickTime Current => new(_tick, _rate.DeltaTime);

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
        private Fixed64 _frameDeltaTime;
        private ulong _pendingTicks;
        private ulong _tick;

        public SimulationClock(TickRate rate, ITimeSource source)
        {
            ArgumentNullException.ThrowIfNull(source);
            if (rate.TicksPerSecond <= 0 || rate.DeltaTime.Raw <= 0)
                throw new ArgumentOutOfRangeException(nameof(rate), "Tick rate must have a positive frequency and duration.");

            _rate = rate;
            _source = source;
            _lastReal = source.Elapsed;
        }

        public FrameTime GetSnapshot() => new(_frameDeltaTime, Alpha, Current);

        public int Advance() => AdvanceCore(null);

        public bool TryStep(out TickTime context)
        {
            if (_pendingTicks == 0)
            {
                context = default;
                return false;
            }

            ulong next = checked(_tick + 1);
            context = new(next, _rate.DeltaTime);
            _pendingTicks--;
            _tick = next;
            return true;
        }

        public int AdvanceClamped(int maxTicksPerFrame)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxTicksPerFrame);

            return AdvanceCore(maxTicksPerFrame);
        }

        private int AdvanceCore(int? limit)
        {
            var now = _source.Elapsed;

            Int128 delta = now > _lastReal ? (Int128)now.Ticks - _lastReal.Ticks : 0;
            Int128 deltaRaw = delta * Fixed64.OneRaw / TimeSpan.TicksPerSecond;
            Int128 raw = deltaRaw + _accumulator.Raw;
            Int128 wanted = raw / _rate.DeltaTime.Raw;
            long remainder = (long)(raw % _rate.DeltaTime.Raw);

            ulong pending = _pendingTicks;
            if (limit is int max)
            {
                pending = Math.Min(pending, (ulong)max);
                wanted = Int128.Min(wanted, (Int128)max - pending);
            }
            else if (wanted > int.MaxValue)
                throw new OverflowException("The number of new ticks exceeds Int32.MaxValue; use AdvanceClamped.");

            int count = (int)wanted;
            pending = checked(pending + (ulong)count);

            if (now > _lastReal) _lastReal = now;
            _frameDeltaTime = Fixed64.FromRaw((long)Int128.Min(deltaRaw, long.MaxValue));
            _accumulator = Fixed64.FromRaw(remainder);
            _pendingTicks = pending;
            return count;
        }
    }
}
