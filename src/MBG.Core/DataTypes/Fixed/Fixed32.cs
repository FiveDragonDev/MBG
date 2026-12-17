using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Core.DataTypes.Fixed
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public readonly struct Fixed32 :
        IUnaryPlusOperators<Fixed32, Fixed32>, IUnaryNegationOperators<Fixed32, Fixed32>,
        IAdditionOperators<Fixed32, Fixed32, Fixed32>, ISubtractionOperators<Fixed32, Fixed32, Fixed32>,
        IMultiplyOperators<Fixed32, Fixed32, Fixed32>, IDivisionOperators<Fixed32, Fixed32, Fixed32>, IModulusOperators<Fixed32, Fixed32, Fixed32>,
        IComparisonOperators<Fixed32, Fixed32, bool>, IComparable<Fixed32>, IComparable,
        IEqualityOperators<Fixed32, Fixed32, bool>, IEquatable<Fixed32>,
        IMinMaxValue<Fixed32>,
        IFormattable, ISpanFormattable
    {
        #region Constants

        public const int ByteSize = sizeof(int);

        public const int IntegerPartSize = 16;
        public const int FractionalBits = 16;

        public const int OneRaw = 1 << FractionalBits;
        public const int HalfRaw = OneRaw >> 1;

        public const uint SignBit = 0x8000_0000u;
        public const uint IntegerPartMask = 0xFFFF_0000u;
        public const uint DecimalPartMask = 0x0000_FFFFu;

        public const float EpsilonF = 1f / OneRaw;
        public const double EpsilonD = 1d / OneRaw;
        public static readonly Fixed32 Epsilon32 = new(1u);
        public static readonly Fixed64 Epsilon64 = Fixed64.One / OneRaw;

        public const float MaxValueF = short.MaxValue + (float)ushort.MaxValue / OneRaw;
        public const float MinValueF = short.MinValue;

        public const double MaxValueD = short.MaxValue + (double)ushort.MaxValue / OneRaw;
        public const double MinValueD = short.MinValue;

        #endregion

        #region Values

        public static readonly Fixed32 Zero = FromRaw(0);
        public static readonly Fixed32 Half = FromRaw(HalfRaw);
        public static readonly Fixed32 One = FromRaw(OneRaw);
        public static readonly Fixed32 MinusOne = FromRaw(-OneRaw);

        public static readonly Fixed32 MinValue = FromRaw(int.MinValue);
        public static readonly Fixed32 MaxValue = FromRaw(int.MaxValue);

        #endregion

        #region Properties

        public int Raw
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => unchecked((int)Bits);
        }

        public int IntegerPart
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Raw >> FractionalBits;
        }

        public uint FractionBits
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (ushort)Bits;
        }

        public bool IsNegative => Raw < 0;
        public bool IsZero => Bits == 0;
        public bool IsPositive => Raw > 0;

        #endregion

        public uint Bits { get; }

        #region Construction

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Fixed32(in uint bits) => Bits = bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Fixed32(in int raw) => Bits = unchecked((uint)raw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromRaw(in int raw) => new(in raw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromBits(in uint bits) => new(in bits);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromInt32(in int value) => new(unchecked(value << FractionalBits));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromUInt32(in uint value) => new(unchecked((int)(value << FractionalBits)));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromInt64(in long value) => new(unchecked((int)(value << FractionalBits)));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromSingle(in float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(nameof(value));

            float raw = MathF.Truncate((float)value * OneRaw);
            if (raw < int.MinValue || raw > int.MaxValue) throw new OverflowException();
            return new((int)raw);
        }

        public static Fixed32 FromDouble(in double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(nameof(value));

            double raw = Math.Truncate((double)value * OneRaw);
            if (raw < int.MinValue || raw > int.MaxValue) throw new OverflowException();
            return new((int)raw);
        }

        public static Fixed32 FromDecimal(in decimal value)
        {
            decimal raw = decimal.Truncate(value * OneRaw);

            return new(checked((int)raw));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromDoubleSaturating(in double value)
        {
            if (double.IsNaN(value)) return Zero;
            if (value <= MinValueD) return MinValue;
            if (value >= MaxValueD) return MaxValue;

            return new((int)(value * OneRaw));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromFixed64(in Fixed64 value) => new(unchecked((int)(value.Raw >> FractionalBits)));

        #endregion

        #region Conversion

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int ToInt32() => Raw / OneRaw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public uint ToUInt32() => unchecked((uint)ToInt32());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public long ToInt64() => Raw / (long)OneRaw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float ToSingle() => Raw * EpsilonF;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double ToDouble() => Raw * EpsilonD;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public decimal ToDecimal() => (decimal)Raw / OneRaw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Fixed32 ToFixed32() => this;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Fixed64 ToFixed64() => new(Raw << FractionalBits);

        #endregion

        #region Arithmetic

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator +(Fixed32 value) => value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator -(Fixed32 value) => new(unchecked(-value.Raw));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator +(Fixed32 left, Fixed32 right) => new(unchecked(left.Raw + right.Raw));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator -(Fixed32 left, Fixed32 right) => new(unchecked(left.Raw - right.Raw));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator *(Fixed32 left, Fixed32 right)
        {
            long product = (long)left.Raw * right.Raw;

            return new(unchecked((int)(product >> FractionalBits)));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator /(Fixed32 left, Fixed32 right)
        {
            long dividend = (long)left.Raw << FractionalBits;

            return new(unchecked((int)(dividend / right.Raw)));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator %(Fixed32 left, Fixed32 right) => new(left.Raw % right.Raw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator *(Fixed32 left, int right) => new(unchecked(left.Raw * right));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator *(int left, Fixed32 right) => right * left;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator /(Fixed32 left, int right) => new(left.Raw / right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator *(Fixed32 left, float right) =>
            FromDoubleSaturating(left.ToDouble() * right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator *(float left, Fixed32 right) => right * left;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator /(Fixed32 left, float right) =>
            FromDoubleSaturating(left.ToDouble() / right);

        #endregion

        #region Checked arithmetic

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 AddChecked(in Fixed32 left, in Fixed32 right) => new(checked(left.Raw + right.Raw));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 SubtractChecked(in Fixed32 left, in Fixed32 right) => new(checked(left.Raw - right.Raw));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 MultiplyChecked(in Fixed32 left, in Fixed32 right)
        {
            long result = ((long)left.Raw * right.Raw) >> FractionalBits;

            return new(checked((int)result));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 DivideChecked(in Fixed32 left, in Fixed32 right)
        {
            long result = ((long)left.Raw << FractionalBits) / right.Raw;

            return new(checked((int)result));
        }

        #endregion

        #region Comparison

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(Fixed32 left, Fixed32 right) => left.Bits == right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(Fixed32 left, Fixed32 right) => left.Bits != right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator <(Fixed32 left, Fixed32 right) => left.Raw < right.Raw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator >(Fixed32 left, Fixed32 right) => left.Raw > right.Raw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator <=(Fixed32 left, Fixed32 right) => left.Raw <= right.Raw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator >=(Fixed32 left, Fixed32 right) => left.Raw >= right.Raw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CompareTo(Fixed32 other) => Raw.CompareTo(other.Raw);

        public int CompareTo(object? obj)
        {
            if (obj is null) return 1;
            if (obj is Fixed32 other) return CompareTo(other);

            throw new ArgumentException("Object must be Fixed32.");
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Fixed32 other) => Bits == other.Bits;

        public override bool Equals(object? obj) => obj is Fixed32 other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => Raw;

        #endregion

        #region Casts

        public static implicit operator Fixed32(in int value) => FromInt32(in value);
        public static explicit operator Fixed32(in uint value) => FromUInt32(in value);
        public static explicit operator Fixed32(in long value) => FromInt64(in value);
        public static explicit operator Fixed32(in float value) => FromSingle(in value);
        public static explicit operator Fixed32(in double value) => FromDouble(in value);
        public static explicit operator Fixed32(in decimal value) => FromDecimal(in value);
        public static explicit operator Fixed32(in Fixed64 value) => FromFixed64(in value);

        public static explicit operator int(in Fixed32 value) => value.ToInt32();
        public static explicit operator uint(in Fixed32 value) => value.ToUInt32();
        public static explicit operator long(in Fixed32 value) => value.ToInt64();
        public static explicit operator float(in Fixed32 value) => value.ToSingle();
        public static explicit operator double(in Fixed32 value) => value.ToDouble();
        public static explicit operator decimal(in Fixed32 value) => value.ToDecimal();
        public static explicit operator Fixed64(in Fixed32 value) => value.ToFixed64();

        #endregion

        #region Generic Math

        public static Fixed32 MinValueStatic => MinValue;
        public static Fixed32 MaxValueStatic => MaxValue;

        static Fixed32 IMinMaxValue<Fixed32>.MinValue => MinValue;
        static Fixed32 IMinMaxValue<Fixed32>.MaxValue => MaxValue;

        #endregion

        #region Parsing / Formatting

        public override string ToString() => ToDouble().ToString("G", CultureInfo.InvariantCulture);
        public string ToString(string? format, IFormatProvider? formatProvider) => ToDouble().ToString(format, formatProvider);

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) =>
            ToDouble().TryFormat(destination, out charsWritten, format, provider);

        public static bool TryParse(ReadOnlySpan<char> value, IFormatProvider? provider, out Fixed32 result)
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
