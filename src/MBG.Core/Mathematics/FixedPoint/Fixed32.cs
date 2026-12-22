using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Core.Mathematics.FixedPoint
{
    /// <summary>Signed 16.16 fixed-point number.</summary>
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public readonly struct Fixed32 :
        IUnaryPlusOperators<Fixed32, Fixed32>, IUnaryNegationOperators<Fixed32, Fixed32>,
        IAdditionOperators<Fixed32, Fixed32, Fixed32>, ISubtractionOperators<Fixed32, Fixed32, Fixed32>,
        IMultiplyOperators<Fixed32, Fixed32, Fixed32>, IDivisionOperators<Fixed32, Fixed32, Fixed32>, IModulusOperators<Fixed32, Fixed32, Fixed32>,
        IComparisonOperators<Fixed32, Fixed32, bool>, IComparable<Fixed32>, IComparable,
        IEqualityOperators<Fixed32, Fixed32, bool>, IEquatable<Fixed32>,
        IMinMaxValue<Fixed32>,
        IFormattable, ISpanFormattable, IParsable<Fixed32>, ISpanParsable<Fixed32>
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
        public static readonly Fixed32 Epsilon32 = new(1);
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

        public int IntegerPart
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Raw >> FractionalBits;
        }

        public uint FractionBits
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => unchecked((ushort)Raw);
        }

        public bool IsNegative => Raw < 0;
        public bool IsZero => Raw == 0;
        public bool IsPositive => Raw > 0;

        #endregion

        public int Raw { get; }

        #region Construction

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Fixed32(int raw) => Raw = raw;

        /// <summary>Creates a value from its raw 16.16 representation.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromRaw(int raw) => new(raw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromInt32(int value) => new(unchecked(value << FractionalBits));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromUInt32(uint value) => new(unchecked((int)(value << FractionalBits)));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromInt64(long value) => new(unchecked((int)(value << FractionalBits)));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromUInt64(ulong value) => new(unchecked((int)(value << FractionalBits)));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromSingle(float value)
        {
            if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (value < MinValueF || value >= MaxValueF) throw new OverflowException();
            return new((int)(value * OneRaw));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromDouble(double value)
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
            double raw = value * OneRaw;
            if (raw < int.MinValue || raw > int.MaxValue) throw new OverflowException();
            return new((int)raw);
        }

        public static Fixed32 FromDecimal(decimal value)
        {
            decimal raw = decimal.Truncate(value * OneRaw);

            return new(checked((int)raw));
        }

        /// <summary>Converts a floating-point value, clamping it to the representable range.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromDoubleSaturating(double value)
        {
            if (double.IsNaN(value)) return Zero;
            if (value <= MinValueD) return MinValue;
            if (value >= MaxValueD) return MaxValue;

            return new((int)(value * OneRaw));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 FromFixed64(Fixed64 value) => new(unchecked((int)(value.Raw >> FractionalBits)));

        #endregion

        #region Conversion

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int ToInt32() => Raw / OneRaw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public uint ToUInt32() => unchecked((uint)ToInt32());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public long ToInt64() => Raw / (long)OneRaw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ulong ToUInt64() => unchecked((ulong)ToInt64());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float ToSingle() => Raw * EpsilonF;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double ToDouble() => Raw * EpsilonD;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public decimal ToDecimal() => (decimal)Raw / OneRaw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Fixed32 ToFixed32() => this;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Fixed64 ToFixed64() => new((long)Raw << FractionalBits);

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

        public static Fixed32 operator *(Fixed32 left, uint right) => left * (long)right;
        public static Fixed32 operator *(uint left, Fixed32 right) => right * left;
        public static Fixed32 operator /(Fixed32 left, uint right) => left / (long)right;

        public static Fixed32 operator *(Fixed32 left, long right) => new(unchecked((int)(left.Raw * right)));
        public static Fixed32 operator *(long left, Fixed32 right) => right * left;
        public static Fixed32 operator /(Fixed32 left, long right) => new((int)(left.Raw / right));

        public static Fixed32 operator *(Fixed32 left, ulong right) => new(unchecked((int)((Int128)left.Raw * right)));
        public static Fixed32 operator *(ulong left, Fixed32 right) => right * left;
        public static Fixed32 operator /(Fixed32 left, ulong right) => new((int)((Int128)left.Raw / right));

        public static Fixed32 operator *(Fixed32 left, double right)
        {
            if (!double.IsFinite(right)) throw new ArgumentOutOfRangeException(nameof(right));
            return FromDoubleSaturating(left.ToDouble() * right);
        }
        public static Fixed32 operator *(double left, Fixed32 right) => right * left;
        public static Fixed32 operator /(Fixed32 left, double right)
        {
            if (!double.IsFinite(right)) throw new ArgumentOutOfRangeException(nameof(right));
            if (right == 0) throw new DivideByZeroException();
            return FromDoubleSaturating(left.ToDouble() / right);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator *(Fixed32 left, float right)
        {
            if (!float.IsFinite(right)) throw new ArgumentOutOfRangeException(nameof(right));
            
            double product = left.Raw * (double)right;
            if (product > int.MaxValue) return MaxValue;
            if (product < int.MinValue) return MinValue;

            return new((int)product);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator *(float left, Fixed32 right) => right * left;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 operator /(Fixed32 left, float right)
        {
            if (!float.IsFinite(right)) throw new ArgumentOutOfRangeException(nameof(right));
            if (right == 0) throw new DivideByZeroException();

            double quotient = left.Raw / (double)right;
            if (quotient > int.MaxValue) return MaxValue;
            if (quotient < int.MinValue) return MinValue;

            return new((int)quotient);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 ShRBits(Fixed32 value, int shift) => new(unchecked((int)((uint)value.Raw >> shift)));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 ShLBits(Fixed32 value, int shift) => new(unchecked((int)((uint)value.Raw << shift)));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 ShRRaw(Fixed32 value, int shift) => new(unchecked(value.Raw >> shift));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 ShLRaw(Fixed32 value, int shift) => new(unchecked(value.Raw << shift));

        #endregion

        #region Checked arithmetic

        public static Fixed32 AddChecked(Fixed32 left, Fixed32 right) => checked(left + right);
        public static Fixed32 SubtractChecked(Fixed32 left, Fixed32 right) => checked(left - right);
        public static Fixed32 MultiplyChecked(Fixed32 left, Fixed32 right) => checked(left * right);
        public static Fixed32 DivideChecked(Fixed32 left, Fixed32 right) => checked(left / right);

        public static Fixed32 operator checked -(Fixed32 value) => new(checked(-value.Raw));

        public static Fixed32 operator checked +(Fixed32 left, Fixed32 right) => new(checked(left.Raw + right.Raw));
        public static Fixed32 operator checked -(Fixed32 left, Fixed32 right) => new(checked(left.Raw - right.Raw));
        public static Fixed32 operator checked *(Fixed32 left, Fixed32 right) => new(checked((int)(((long)left.Raw * right.Raw) >> FractionalBits)));
        public static Fixed32 operator checked /(Fixed32 left, Fixed32 right) => new(checked((int)(((long)left.Raw << FractionalBits) / right.Raw)));

        public static Fixed32 operator checked *(Fixed32 left, int right) => new(checked(left.Raw * right));
        public static Fixed32 operator checked *(int left, Fixed32 right) => checked(right * left);

        public static Fixed32 operator checked *(Fixed32 left, uint right) => checked(left * (long)right);
        public static Fixed32 operator checked *(uint left, Fixed32 right) => checked(right * left);

        public static Fixed32 operator checked *(Fixed32 left, long right) => new(checked((int)((Int128)left.Raw * right)));
        public static Fixed32 operator checked *(long left, Fixed32 right) => checked(right * left);

        public static Fixed32 operator checked *(Fixed32 left, ulong right) => new(checked((int)((Int128)left.Raw * right)));
        public static Fixed32 operator checked *(ulong left, Fixed32 right) => checked(right * left);

        #endregion

        #region Comparison

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(Fixed32 left, Fixed32 right) => left.Raw == right.Raw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(Fixed32 left, Fixed32 right) => left.Raw != right.Raw;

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
        public bool Equals(Fixed32 other) => Raw == other.Raw;

        public override bool Equals(object? obj) => obj is Fixed32 other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => Raw;

        #endregion

        #region Casts

        public static implicit operator Fixed32(int value) => FromInt32(value);
        public static explicit operator Fixed32(uint value) => FromUInt32(value);
        public static explicit operator Fixed32(long value) => FromInt64(value);
        public static explicit operator Fixed32(ulong value) => FromUInt64(value);
        public static explicit operator Fixed32(float value) => FromSingle(value);
        public static explicit operator Fixed32(double value) => FromDouble(value);
        public static explicit operator Fixed32(decimal value) => FromDecimal(value);
        public static explicit operator Fixed32(Fixed64 value) => FromFixed64(value);

        public static explicit operator int(Fixed32 value) => value.ToInt32();
        public static explicit operator uint(Fixed32 value) => value.ToUInt32();
        public static explicit operator long(Fixed32 value) => value.ToInt64();
        public static explicit operator ulong(Fixed32 value) => value.ToUInt64();
        public static explicit operator float(Fixed32 value) => value.ToSingle();
        public static explicit operator double(Fixed32 value) => value.ToDouble();
        public static explicit operator decimal(Fixed32 value) => value.ToDecimal();
        public static implicit operator Fixed64(Fixed32 value) => value.ToFixed64();

        public static Fixed32 FromInt32Checked(int value) => new(checked((int)((long)value << FractionalBits)));
        public static explicit operator checked Fixed32(uint value) => new(checked((int)((long)value << FractionalBits)));
        public static explicit operator checked Fixed32(long value) => new(checked((int)((Int128)value << FractionalBits)));
        public static explicit operator checked Fixed32(ulong value) => new(checked((int)((Int128)value << FractionalBits)));
        public static explicit operator checked Fixed32(Fixed64 value) => new(checked((int)(value.Raw >> FractionalBits)));

        #endregion

        #region Generic Math

        public static Fixed32 MinValueStatic => MinValue;
        public static Fixed32 MaxValueStatic => MaxValue;

        static Fixed32 IMinMaxValue<Fixed32>.MinValue => MinValue;
        static Fixed32 IMinMaxValue<Fixed32>.MaxValue => MaxValue;

        #endregion

        #region Parsing / Formatting

        public static Fixed32 Parse(string value, IFormatProvider? provider = null)
        {
            ArgumentNullException.ThrowIfNull(value);
            return Parse(value.AsSpan(), provider);
        }

        public static Fixed32 Parse(ReadOnlySpan<char> value, IFormatProvider? provider = null) =>
            FromDouble(double.Parse(value, NumberStyles.Float | NumberStyles.AllowThousands, provider));

        public static bool TryParse(string? value, IFormatProvider? provider, out Fixed32 result) =>
            TryParse(value.AsSpan(), provider, out result);

        public static bool TryParse(string? value, out Fixed32 result) => TryParse(value, null, out result);
        public static bool TryParse(ReadOnlySpan<char> value, out Fixed32 result) => TryParse(value, null, out result);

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
