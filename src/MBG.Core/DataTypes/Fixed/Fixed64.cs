using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Core.DataTypes.Fixed
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public readonly struct Fixed64 :
        IUnaryPlusOperators<Fixed64, Fixed64>, IUnaryNegationOperators<Fixed64, Fixed64>,
        IAdditionOperators<Fixed64, Fixed64, Fixed64>, ISubtractionOperators<Fixed64, Fixed64, Fixed64>,
        IMultiplyOperators<Fixed64, Fixed64, Fixed64>, IDivisionOperators<Fixed64, Fixed64, Fixed64>, IModulusOperators<Fixed64, Fixed64, Fixed64>,
        IComparisonOperators<Fixed64, Fixed64, bool>, IComparable<Fixed64>, IComparable,
        IEqualityOperators<Fixed64, Fixed64, bool>, IEquatable<Fixed64>,
        IMinMaxValue<Fixed64>,
        IFormattable, ISpanFormattable
    {
        #region Constants

        public const int ByteSize = sizeof(long);

        public const int IntegerPartSize = 32;
        public const int FractionalBits = 32;

        public const long OneRaw = 1L << FractionalBits;
        public const long HalfRaw = OneRaw >> 1;

        public const ulong SignBit = 0x8000_0000_0000_0000ul;
        public const ulong IntegerPartMask = 0xFFFF_FFFF_0000_0000ul;
        public const ulong DecimalPartMask = 0x0000_0000_FFFF_FFFFul;

        public const float EpsilonF = 1f / OneRaw;
        public const double EpsilonD = 1d / OneRaw;
        public static readonly Fixed64 Epsilon64 = new(1ul);

        public const float MaxValueF = int.MaxValue + (float)uint.MaxValue / OneRaw;
        public const float MinValueF = int.MinValue;

        public const double MaxValueD = int.MaxValue + (double)uint.MaxValue / OneRaw;
        public const double MinValueD = int.MinValue;

        #endregion

        #region Values

        public static readonly Fixed64 Zero = FromRaw(0);
        public static readonly Fixed64 One = FromRaw(OneRaw);
        public static readonly Fixed64 Half = FromRaw(HalfRaw);
        public static readonly Fixed64 MinusOne = FromRaw(-OneRaw);

        public static readonly Fixed64 MinValue = FromRaw(long.MinValue);
        public static readonly Fixed64 MaxValue = FromRaw(long.MaxValue);

        #endregion

        #region Properties

        public long Raw
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => unchecked((long)Bits);
        }

        public long IntegerPart
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Raw >> FractionalBits;
        }

        public ulong FractionBits
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (uint)Bits;
        }

        public bool IsNegative => Raw < 0;
        public bool IsZero => Bits == 0;
        public bool IsPositive => Raw > 0;

        #endregion

        public ulong Bits { get; }

        #region Construction

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Fixed64(in ulong bits) => Bits = bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Fixed64(in long raw) => Bits = unchecked((ulong)raw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromRaw(in long raw) => new(in raw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromBits(in ulong bits) => new(in bits);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromInt64(in long value) => new(unchecked(value << FractionalBits));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromUInt64(in ulong value) => new(unchecked((long)(value << FractionalBits)));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromSingle(in float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(nameof(value));

            float raw = MathF.Truncate((float)value * OneRaw);
            if (raw < long.MinValue || raw > long.MaxValue) throw new OverflowException();
            return new((long)raw);
        }

        public static Fixed64 FromDouble(in double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(nameof(value));

            double raw = Math.Truncate((double)value * OneRaw);
            if (raw < long.MinValue || raw > long.MaxValue) throw new OverflowException();
            return new((long)raw);
        }

        public static Fixed64 FromDecimal(in decimal value)
        {
            decimal raw = decimal.Truncate(value * OneRaw);

            return new(checked((long)raw));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromDoubleSaturating(in double value)
        {
            if (double.IsNaN(value)) return Zero;
            if (value <= MinValueD) return MinValue;
            if (value >= MaxValueD) return MaxValue;

            return new((long)(value * OneRaw));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromFixed32(in Fixed32 value) => new(value.Raw << Fixed32.FractionalBits);

        #endregion

        #region Conversion

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public long ToInt64() => Raw / OneRaw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ulong ToUInt64() => unchecked((ulong)ToInt64());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float ToSingle() => Raw * EpsilonF;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double ToDouble() => Raw * EpsilonD;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public decimal ToDecimal() => (decimal)Raw / OneRaw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Fixed64 ToFixed64() => this;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Fixed32 ToFixed32() => new(unchecked((int)(Bits >> Fixed32.FractionalBits)));

        #endregion

        #region Arithmetic

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator +(Fixed64 value) => value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator -(Fixed64 value) => new(unchecked(-value.Raw));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator +(Fixed64 left, Fixed64 right) => new(unchecked(left.Raw + right.Raw));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator -(Fixed64 left, Fixed64 right) => new(unchecked(left.Raw - right.Raw));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator *(Fixed64 left, Fixed64 right)
        {
            Int128 product = (Int128)left.Raw * right.Raw;

            return new(unchecked((long)(product >> FractionalBits)));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator /(Fixed64 left, Fixed64 right)
        {
            Int128 dividend = (Int128)left.Raw << FractionalBits;

            return new(unchecked((long)(dividend / right.Raw)));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator %(Fixed64 left, Fixed64 right) => new(left.Raw % right.Raw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator *(Fixed64 left, int right) => new(unchecked(left.Raw * right));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator *(int left, Fixed64 right) => right * left;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator /(Fixed64 left, int right) => new(left.Raw / right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator *(Fixed64 left, float right) =>
            FromDoubleSaturating(left.ToDouble() * right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator *(float left, Fixed64 right) => right * left;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator /(Fixed64 left, float right) =>
            FromDoubleSaturating(left.ToDouble() / right);

        #endregion

        #region Checked arithmetic

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 AddChecked(in Fixed64 left, in Fixed64 right) => new(checked(left.Raw + right.Raw));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 SubtractChecked(in Fixed64 left, in Fixed64 right) => new(checked(left.Raw - right.Raw));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 MultiplyChecked(in Fixed64 left, in Fixed64 right)
        {
            Int128 result = ((Int128)left.Raw * right.Raw) >> FractionalBits;

            return new(checked((long)result));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 DivideChecked(in Fixed64 left, in Fixed64 right)
        {
            Int128 result = ((Int128)left.Raw << FractionalBits) / right.Raw;

            return new(checked((long)result));
        }

        #endregion

        #region Comparison

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(Fixed64 left, Fixed64 right) => left.Bits == right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(Fixed64 left, Fixed64 right) => left.Bits != right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator <(Fixed64 left, Fixed64 right) => left.Raw < right.Raw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator >(Fixed64 left, Fixed64 right) => left.Raw > right.Raw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator <=(Fixed64 left, Fixed64 right) => left.Raw <= right.Raw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator >=(Fixed64 left, Fixed64 right) => left.Raw >= right.Raw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CompareTo(Fixed64 other) => Raw.CompareTo(other.Raw);

        public int CompareTo(object? obj)
        {
            if (obj is null) return 1;
            if (obj is Fixed64 other) return CompareTo(other);

            throw new ArgumentException("Object must be Fixed64.");
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Fixed64 other) => Bits == other.Bits;

        public override bool Equals(object? obj) => obj is Fixed64 other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => unchecked((int)Raw) ^ (int)(Raw >> 32);

        #endregion

        #region Casts

        public static explicit operator Fixed64(in long value) => FromInt64(in value);
        public static explicit operator Fixed64(in ulong value) => FromUInt64(in value);
        public static explicit operator Fixed64(in float value) => FromSingle(in value);
        public static explicit operator Fixed64(in double value) => FromDouble(in value);
        public static explicit operator Fixed64(in decimal value) => FromDecimal(in value);

        public static explicit operator long(in Fixed64 value) => value.ToInt64();
        public static explicit operator ulong(in Fixed64 value) => value.ToUInt64();
        public static explicit operator float(in Fixed64 value) => value.ToSingle();
        public static explicit operator double(in Fixed64 value) => value.ToDouble();
        public static explicit operator decimal(in Fixed64 value) => value.ToDecimal();

        #endregion

        #region Generic Math

        public static Fixed64 MinValueStatic => MinValue;
        public static Fixed64 MaxValueStatic => MaxValue;

        static Fixed64 IMinMaxValue<Fixed64>.MinValue => MinValue;
        static Fixed64 IMinMaxValue<Fixed64>.MaxValue => MaxValue;

        #endregion

        #region Parsing / Formatting

        public override string ToString() => ToDouble().ToString("G", CultureInfo.InvariantCulture);
        public string ToString(string? format, IFormatProvider? formatProvider) => ToDouble().ToString(format, formatProvider);

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) =>
            ToDouble().TryFormat(destination, out charsWritten, format, provider);

        public static bool TryParse(ReadOnlySpan<char> value, IFormatProvider? provider, out Fixed64 result)
        {
            if (double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, provider, out double parsed))
            {
                if (double.IsFinite(parsed) &&
                    parsed >= MinValueD && parsed <= MaxValueD)
                {
                    result = FromDouble(parsed);
                    return true;
                }
            }

            result = Zero;
            return false;
        }

        #endregion
    }
}
