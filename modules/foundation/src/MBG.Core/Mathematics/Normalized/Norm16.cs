using MBG.Core.Mathematics.FixedPoint;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace MBG.Core.Mathematics.Normalized
{
    /// <summary>A value in the inclusive range [0, 1], stored in 16 bits.</summary>
    public readonly struct Norm16 :
        IAdditionOperators<Norm16, Norm16, Norm16>, ISubtractionOperators<Norm16, Norm16, Norm16>,
        IMultiplyOperators<Norm16, Norm16, Norm16>, IDivisionOperators<Norm16, Norm16, Norm16>,
        IComparisonOperators<Norm16, Norm16, bool>, IComparable<Norm16>, IComparable,
        IEqualityOperators<Norm16, Norm16, bool>, IEquatable<Norm16>
    {
        #region Constants

        public const int ByteSize = sizeof(short);

        public const ushort OneRaw = ushort.MaxValue;
        public const ushort HalfRaw = OneRaw >>> 1;

        public const float EpsilonF = 1f / OneRaw;
        public const double EpsilonD = 1d / OneRaw;
        public static readonly Fixed32 Epsilon32 = Fixed32.One / OneRaw;
        public static readonly Fixed64 Epsilon64 = Fixed64.One / OneRaw;

        public const float MaxValueF = 1;
        public const float MinValueF = 0;

        public const double MaxValueD = 1;
        public const double MinValueD = 0;

        #endregion

        #region Values

        public static readonly Norm16 Zero = FromBits(0);
        public static readonly Norm16 Half = FromBits(HalfRaw);
        public static readonly Norm16 One = FromBits(OneRaw);

        #endregion

        #region Properties

        public bool IsZero => Bits == 0;
        public bool IsOne => Bits == OneRaw;

        #endregion

        public ushort Bits { get; }

        #region Construction

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Norm16(ushort bits) => Bits = bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 FromBits(ushort bits) => new(bits);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 FromBoolean(bool value) => value ? One : Zero;

        /// <summary>Converts a non-negative ratio in [0, 1], rounding down.</summary>
        public static Norm16 FromRatio(long numerator, long denominator)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(denominator);
            if (numerator < 0 || numerator > denominator)
                throw new ArgumentOutOfRangeException(nameof(numerator));
            return new((ushort)((Int128)numerator * OneRaw / denominator));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 FromSingle(float value)
        {
            if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value), "Value must be finite.");
            if (value < 0 || value > 1) throw new OverflowException();
            return new((ushort)MathF.Round(value * OneRaw));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 FromDouble(double value)
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value), "Value must be finite.");
            if (value < 0 || value > 1) throw new OverflowException();
            return new((ushort)Math.Round(value * OneRaw));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 FromDecimal(decimal value)
        {
            if (value < 0 || value > 1) throw new OverflowException();
            return new((ushort)decimal.Round(value * OneRaw));
        }

        /// <summary>Converts a value to <see cref="Norm16"/>, clamping it to [0, 1].</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 FromDoubleSaturating(double value)
        {
            if (double.IsNaN(value)) return Zero;
            if (value <= MinValueD) return Zero;
            if (value >= MaxValueD) return One;
            return new((ushort)Math.Round(value * OneRaw));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 FromFixed32(Fixed32 value)
        {
            if (value.Raw < 0 || value.Raw > Fixed32.One.Raw)
                throw new ArgumentOutOfRangeException(nameof(value));

            var raw = (ulong)(uint)value.Raw * OneRaw;
            return new((ushort)(raw >> Fixed32.FractionalBits));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 FromFixed64(Fixed64 value)
        {
            if (value.Raw < 0 || value.Raw > Fixed64.One.Raw)
                throw new ArgumentOutOfRangeException(nameof(value));

            ulong raw = (ulong)value.Raw * OneRaw;
            return new((ushort)(raw >> Fixed64.FractionalBits));
        }

        #endregion

        #region Conversion

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float ToSingle() => Bits * EpsilonF;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double ToDouble() => Bits * EpsilonD;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public decimal ToDecimal() => (decimal)Bits / OneRaw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Norm16 ToNorm16() => this;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Fixed32 ToFixed32() => Fixed32.FromRaw(Bits + (Bits == OneRaw ? 1 : 0));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Fixed64 ToFixed64() => Fixed64.FromRaw(Bits * 65537L + (Bits == OneRaw ? 1 : 0));

        #endregion

        #region Arithmetic

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 OneMinus(Norm16 value) => new((ushort)~value.Bits);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 operator +(Norm16 left, Norm16 right)
        {
            int value = left.Bits + right.Bits;
            return new((ushort)(value > OneRaw ? OneRaw : value));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 operator -(Norm16 left, Norm16 right)
        {
            int value = left.Bits - right.Bits;
            return new((ushort)(value < 0 ? 0 : value));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 operator *(Norm16 left, Norm16 right)
        {
            uint value = (uint)left.Bits * right.Bits;
            return new((ushort)(value / OneRaw));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 operator /(Norm16 left, Norm16 right)
        {
            if (right.Bits == 0) throw new DivideByZeroException();
            if (left.Bits >= right.Bits) return One;
            uint value = (uint)left.Bits * OneRaw / right.Bits;
            return new((ushort)(value > OneRaw ? OneRaw : value));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 operator *(Norm16 left, int right)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(right);
            long value = (long)left.Bits * right;
            return new((ushort)Math.Min(value, OneRaw));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 operator *(int left, Norm16 right) => right * left;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 operator /(Norm16 left, int right)
        {
            if (right == 0) throw new DivideByZeroException();
            ArgumentOutOfRangeException.ThrowIfNegative(right);
            return new((ushort)(left.Bits / right));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 operator *(Norm16 left, float right)
        {
            if (!float.IsFinite(right)) throw new ArgumentOutOfRangeException(nameof(right), "Multiplier must be finite.");
            if (right < 0) throw new ArgumentOutOfRangeException(nameof(right), "Multiplier must be non-negative.");

            float product = left.Bits * right;
            return product >= OneRaw ? One : new((ushort)MathF.Round(product));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 operator *(float left, Norm16 right) => right * left;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Norm16 operator /(Norm16 left, float right)
        {
            if (!float.IsFinite(right)) throw new ArgumentOutOfRangeException(nameof(right), "Divisor must be finite.");
            if (right == 0) throw new DivideByZeroException();
            if (right < 0) throw new ArgumentOutOfRangeException(nameof(right), "Divisor must be non-negative.");

            double quotient = left.Bits / (double)right;
            return quotient >= OneRaw ? One : new((ushort)Math.Round(quotient));
        }

        #endregion

        #region Comparison

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(Norm16 left, Norm16 right) => left.Bits == right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(Norm16 left, Norm16 right) => left.Bits != right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator <(Norm16 left, Norm16 right) => left.Bits < right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator >(Norm16 left, Norm16 right) => left.Bits > right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator <=(Norm16 left, Norm16 right) => left.Bits <= right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator >=(Norm16 left, Norm16 right) => left.Bits >= right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CompareTo(Norm16 other) => Bits.CompareTo(other.Bits);

        public int CompareTo(object? obj)
        {
            if (obj is null) return 1;
            if (obj is Norm16 other) return CompareTo(other);

            throw new ArgumentException("Object must be Norm16.");
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Norm16 other) => Bits == other.Bits;

        public override bool Equals(object? obj) => obj is Norm16 other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => Bits;

        #endregion

        #region Casts

        public static explicit operator Norm16(bool value) => FromBoolean(value);
        public static explicit operator Norm16(float value) => FromSingle(value);
        public static explicit operator Norm16(double value) => FromDouble(value);
        public static explicit operator Norm16(decimal value) => FromDecimal(value);
        public static explicit operator Norm16(Fixed32 value) => FromFixed32(value);
        public static explicit operator Norm16(Fixed64 value) => FromFixed64(value);

        public static explicit operator float(Norm16 value) => value.ToSingle();
        public static explicit operator double(Norm16 value) => value.ToDouble();
        public static explicit operator decimal(Norm16 value) => value.ToDecimal();
        public static explicit operator Fixed32(Norm16 value) => value.ToFixed32();
        public static explicit operator Fixed64(Norm16 value) => value.ToFixed64();

        #endregion

        #region Parsing / Formatting

        public override string ToString() => ToDouble().ToString("G", CultureInfo.InvariantCulture);

        #endregion
    }
}
