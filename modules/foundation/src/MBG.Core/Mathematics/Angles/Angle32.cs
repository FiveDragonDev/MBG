using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Normalized;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace MBG.Core.Mathematics.Angles
{
    /// <summary>An angle stored as one turn mapped to the full <see cref="uint"/> range.</summary>
    public readonly struct Angle32 :
        IAdditionOperators<Angle32, Angle32, Angle32>, ISubtractionOperators<Angle32, Angle32, Angle32>,
        IEqualityOperators<Angle32, Angle32, bool>, IEquatable<Angle32>,
        IComparable<Angle32>, IComparable
    {
        #region Constants

        public const int ByteSize = sizeof(uint);

        public const ulong OneRaw = 1UL << 32;

        public const uint HalfRaw = 1u << 31;
        public const uint QuarterRaw = 1u << 30;
        public const uint ThreeQuarterRaw = 3u << 30;

        public const float EpsilonF = MathF.Tau / OneRaw;
        public const double EpsilonD = Math.Tau / OneRaw;

        public static readonly Fixed32 Epsilon32 = FixedMath.Tau32 / OneRaw;
        public static readonly Fixed64 Epsilon64 = FixedMath.Tau64 / OneRaw;

        #endregion

        #region Values

        public static readonly Angle32 Zero = FromBits(0);
        public static readonly Angle32 QuarterTurn = FromBits(QuarterRaw);
        public static readonly Angle32 HalfTurn = FromBits(HalfRaw);
        public static readonly Angle32 ThreeQuarterTurn = FromBits(ThreeQuarterRaw);

        #endregion

        #region Properties

        public bool IsZero => Bits == 0;
        public bool IsHalfTurn => Bits == HalfRaw;

        public bool IsInFirstQuadrant => Bits <= 0x4000_0000;
        public bool IsInSecondQuadrant => Bits > 0x4000_0000 && Bits <= 0x8000_0000;
        public bool IsInThirdQuadrant => Bits > 0x8000_0000 && Bits <= 0xC000_0000;
        public bool IsInFourthQuadrant => Bits > 0xC000_0000;

        #endregion

        public uint Bits { get; }

        #region Construction

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Angle32(uint bits) => Bits = bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Angle32 FromBits(uint bits) => new(bits);

        /// <summary>Converts radians to the normalized range [0, 2π).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Angle32 FromRadians(float radians)
        {
            if (!float.IsFinite(radians)) throw new ArgumentOutOfRangeException(nameof(radians));

            return FromRadians((double)radians);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Angle32 FromRadians(double radians)
        {
            if (!double.IsFinite(radians)) throw new ArgumentOutOfRangeException(nameof(radians));

            double normalized = radians % Math.Tau;
            if (normalized < 0) normalized += Math.Tau;

            double raw = (normalized / Math.Tau) * OneRaw;
            ulong rounded = (ulong)Math.Round(raw);

            return new(unchecked((uint)rounded));
        }

        /// <summary>Converts degrees to the normalized range [0, 360).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Angle32 FromDegrees(float degrees)
        {
            if (!float.IsFinite(degrees)) throw new ArgumentOutOfRangeException(nameof(degrees));

            return FromDegrees((double)degrees);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Angle32 FromDegrees(double degrees)
        {
            if (!double.IsFinite(degrees)) throw new ArgumentOutOfRangeException(nameof(degrees));

            double normalized = degrees % 360;
            if (normalized < 0) normalized += 360;

            double raw = (normalized / 360) * OneRaw;
            return new(unchecked((uint)Math.Round(raw)));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Angle32 FromFixed32(Fixed32 radians) => FromRadians(radians.ToDouble());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Angle32 FromFixed64(Fixed64 radians) => FromRadians(radians.ToDouble());

        #endregion

        #region Conversion

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double ToRadians() => Bits * EpsilonD;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float ToRadiansF() => Bits * EpsilonF;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double ToDegrees() => Bits * (360.0 / OneRaw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float ToDegreesF() => Bits * (360.0f / OneRaw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Fixed32 ToFixed32() => Fixed32.FromDouble(ToRadians());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Fixed64 ToFixed64() => Fixed64.FromDouble(ToRadians());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Angle32 ToAngle32() => this;

        #endregion

        #region Arithmetic

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Angle32 operator -(Angle32 value) =>
            new(unchecked(0u - value.Bits));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Angle32 operator +(Angle32 left, Angle32 right) =>
            new(unchecked(left.Bits + right.Bits));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Angle32 operator -(Angle32 left, Angle32 right) =>
            new(unchecked(left.Bits - right.Bits));

        #endregion

        #region Angular Math

        /// <summary>Returns the signed shortest turn from <paramref name="from"/> to <paramref name="to"/>.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ShortestDifference(Angle32 from, Angle32 to) =>
            unchecked((int)(to.Bits - from.Bits));

        /// <summary>Interpolates along the shortest arc. Half-turn ties take the negative arc.</summary>
        public static Angle32 Lerp(Angle32 from, Angle32 to, Norm16 amount)
        {
            long offset = (long)ShortestDifference(from, to) * amount.Bits / Norm16.OneRaw;
            return new(unchecked(from.Bits + (uint)offset));
        }

        /// <summary>Moves along the shortest arc by at most maxDelta (at most a half turn).</summary>
        public static Angle32 MoveTowards(Angle32 from, Angle32 to, Angle32 maxDelta)
        {
            if (maxDelta.Bits > HalfRaw) throw new ArgumentOutOfRangeException(nameof(maxDelta));
            long delta = ShortestDifference(from, to);
            if (Math.Abs(delta) <= maxDelta.Bits) return to;
            long step = delta < 0 ? -(long)maxDelta.Bits : maxDelta.Bits;
            return new(unchecked(from.Bits + (uint)step));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Angle32 Lerp(Angle32 from, Angle32 to, float amount)
        {
            if (!float.IsFinite(amount)) throw new ArgumentOutOfRangeException(nameof(amount));

            int delta = ShortestDifference(from, to);

            long offset = (long)Math.Round(delta * (double)amount);
            return new(unchecked(from.Bits + (uint)offset));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Angle32 AbsDifference(Angle32 left, Angle32 right)
        {
            int delta = ShortestDifference(left, right);
            uint magnitude = (uint)Math.Abs((long)delta);

            return new(magnitude);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (double Sin, double Cos) SinCos(Angle32 value) => Math.SinCos(value.ToRadians());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Sin(Angle32 value) => Math.Sin(value.ToRadians());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Cos(Angle32 value) => Math.Cos(value.ToRadians());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Tan(Angle32 value) => Math.Tan(value.ToRadians());

        #endregion

        #region Comparison

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(Angle32 left, Angle32 right) => left.Bits == right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(Angle32 left, Angle32 right) => left.Bits != right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CompareTo(Angle32 other) => Bits.CompareTo(other.Bits);
        public int CompareTo(object? obj)
        {
            if (obj is null) return 1;
            if (obj is Angle32 other) return CompareTo(other);

            throw new ArgumentException($"Object must be {nameof(Angle32)}.");
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Angle32 other) => Bits == other.Bits;
        public override bool Equals(object? obj) => obj is Angle32 other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => (int)Bits;

        #endregion

        #region Casts

        public static explicit operator Angle32(float value) => FromRadians(value);
        public static explicit operator Angle32(double value) => FromRadians(value);
        public static explicit operator Angle32(Fixed32 value) => FromFixed32(value);
        public static explicit operator Angle32(Fixed64 value) => FromFixed64(value);

        public static explicit operator double(Angle32 value) => value.ToRadians();
        public static explicit operator float(Angle32 value) => value.ToRadiansF();
        public static explicit operator Fixed32(Angle32 value) => value.ToFixed32();
        public static explicit operator Fixed64(Angle32 value) => value.ToFixed64();

        #endregion

        #region Parsing / Formatting

        public override string ToString() => ToRadians().ToString("G", CultureInfo.InvariantCulture);

        #endregion
    }
}
