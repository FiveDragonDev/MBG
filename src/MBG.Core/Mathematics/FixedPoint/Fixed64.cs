using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Core.Mathematics.FixedPoint
{
    /// <summary>Signed 32.32 fixed-point number.</summary>
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public readonly struct Fixed64 :
        IUnaryPlusOperators<Fixed64, Fixed64>, IUnaryNegationOperators<Fixed64, Fixed64>,
        IAdditionOperators<Fixed64, Fixed64, Fixed64>, ISubtractionOperators<Fixed64, Fixed64, Fixed64>,
        IMultiplyOperators<Fixed64, Fixed64, Fixed64>, IDivisionOperators<Fixed64, Fixed64, Fixed64>, IModulusOperators<Fixed64, Fixed64, Fixed64>,
        IComparisonOperators<Fixed64, Fixed64, bool>, IComparable<Fixed64>, IComparable,
        IEqualityOperators<Fixed64, Fixed64, bool>, IEquatable<Fixed64>,
        IMinMaxValue<Fixed64>,
        IFormattable, ISpanFormattable, IParsable<Fixed64>, ISpanParsable<Fixed64>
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
        public static readonly Fixed64 Epsilon64 = new(1L);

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

        public long IntegerPart
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Raw >> FractionalBits;
        }

        public ulong FractionBits
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (uint)Raw;
        }

        public bool IsNegative => Raw < 0;
        public bool IsZero => Raw == 0;
        public bool IsPositive => Raw > 0;

        #endregion

        public long Raw { get; }

        #region Construction

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Fixed64(long raw) => Raw = raw;

        /// <summary>Creates a value from its raw 32.32 representation.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromRaw(long raw) => new(raw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromInt32(int value) => new((long)value << FractionalBits);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromUInt32(uint value) => FromUInt64(value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromInt64(long value) => new(unchecked(value << FractionalBits));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromUInt64(ulong value) => new(unchecked((long)(value << FractionalBits)));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromSingle(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(nameof(value));

            double raw = (double)value * OneRaw;
            if (raw < long.MinValue || raw >= (double)long.MaxValue + 1) throw new OverflowException();
            return new((long)raw);
        }

        public static Fixed64 FromDouble(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(nameof(value));

            double raw = value * OneRaw;
            if (raw < long.MinValue || raw >= (double)long.MaxValue + 1) throw new OverflowException();
            return new((long)raw);
        }

        public static Fixed64 FromDecimal(decimal value)
        {
            decimal raw = decimal.Truncate(value * OneRaw);

            return new(checked((long)raw));
        }

        /// <summary>Converts a floating-point value, clamping it to the representable range.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromDoubleSaturating(double value)
        {
            if (double.IsNaN(value)) return Zero;
            if (value <= MinValueD) return MinValue;
            if (value >= MaxValueD) return MaxValue;

            return new((long)(value * OneRaw));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromTimeSpan(TimeSpan time)
        {
            long t = time.Ticks;

            // Fast path for frames
            if (t > int.MinValue && t < int.MaxValue)
                return new((t << 32) / TimeSpan.TicksPerSecond);

            // time > 214 or < -214 seconds
            const long TPS = TimeSpan.TicksPerSecond;
            long whole = t / TPS;
            long frac = t - whole * TPS;
            return new((whole << 32) + ((frac << 32) / TPS));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 FromFixed32(Fixed32 value) => new((long)value.Raw << Fixed32.FractionalBits);

        #endregion

        #region Conversion

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int ToInt32() => (int)ToInt64();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public uint ToUInt32() => unchecked((uint)ToInt64());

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
        public Fixed32 ToFixed32() => new(unchecked((int)(Raw >> Fixed32.FractionalBits)));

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

        // Keep integer scalars out of the floating-point overloads.
        public static Fixed64 operator *(Fixed64 left, long right) => new(unchecked(left.Raw * right));
        public static Fixed64 operator *(long left, Fixed64 right) => right * left;
        public static Fixed64 operator /(Fixed64 left, long right) => new(left.Raw / right);
        public static Fixed64 operator *(Fixed64 left, uint right) => left * (long)right;
        public static Fixed64 operator *(uint left, Fixed64 right) => right * left;
        public static Fixed64 operator /(Fixed64 left, uint right) => left / (long)right;
        public static Fixed64 operator *(Fixed64 left, ulong right) => new(unchecked((long)((Int128)left.Raw * right)));
        public static Fixed64 operator *(ulong left, Fixed64 right) => right * left;
        public static Fixed64 operator /(Fixed64 left, ulong right) => new((long)((Int128)left.Raw / right));

        /// <summary>Scales by a finite double, truncating and saturating the result.</summary>
        public static Fixed64 operator *(Fixed64 left, double right)
        {
            if (!double.IsFinite(right)) throw new ArgumentOutOfRangeException(nameof(right));
            return FromDoubleSaturating(left.ToDouble() * right);
        }

        public static Fixed64 operator *(double left, Fixed64 right) => right * left;

        public static Fixed64 operator /(Fixed64 left, double right)
        {
            if (!double.IsFinite(right)) throw new ArgumentOutOfRangeException(nameof(right));
            if (right == 0) throw new DivideByZeroException();
            return FromDoubleSaturating(left.ToDouble() / right);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator *(Fixed64 left, float right)
        {
            if (!float.IsFinite(right)) throw new ArgumentOutOfRangeException(nameof(right));

            double product = left.Raw * (double)right;
            if (product >= (double)long.MaxValue + 1) return MaxValue;
            if (product < long.MinValue) return MinValue;

            return new((long)product);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator *(float left, Fixed64 right) => right * left;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 operator /(Fixed64 left, float right)
        {
            if (!float.IsFinite(right)) throw new ArgumentOutOfRangeException(nameof(right));
            if (right == 0) throw new DivideByZeroException();

            double quotient = left.Raw / (double)right;
            if (quotient >= (double)long.MaxValue + 1) return MaxValue;
            if (quotient < long.MinValue) return MinValue;

            return new((long)quotient);
        }

        /// <summary>Multiplies two 16.16 values and keeps the full 32.32 result.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 MultiplyCast(Fixed32 left, Fixed32 right) => Fixed64.FromRaw((long)left.Raw * right.Raw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 ShRBits(Fixed64 value, int shift) => new(unchecked((long)((ulong)value.Raw >> shift)));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 ShLBits(Fixed64 value, int shift) => new(unchecked((long)((ulong)value.Raw << shift)));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 ShRRaw(Fixed64 value, int shift) => new(unchecked(value.Raw >> shift));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 ShLRaw(Fixed64 value, int shift) => new(unchecked(value.Raw << shift));

        #endregion

        #region Checked arithmetic

        public static Fixed64 operator checked -(Fixed64 value) => new(checked(-value.Raw));
        public static Fixed64 operator checked +(Fixed64 left, Fixed64 right) => AddChecked(left, right);
        public static Fixed64 operator checked -(Fixed64 left, Fixed64 right) => SubtractChecked(left, right);
        public static Fixed64 operator checked *(Fixed64 left, Fixed64 right) => MultiplyChecked(left, right);
        public static Fixed64 operator checked /(Fixed64 left, Fixed64 right) => DivideChecked(left, right);
        public static Fixed64 operator checked *(Fixed64 left, int right) => new(checked(left.Raw * right));
        public static Fixed64 operator checked *(int left, Fixed64 right) => checked(right * left);
        public static Fixed64 operator checked *(Fixed64 left, long right) => new(checked(left.Raw * right));
        public static Fixed64 operator checked *(long left, Fixed64 right) => checked(right * left);
        public static Fixed64 operator checked *(Fixed64 left, uint right) => checked(left * (long)right);
        public static Fixed64 operator checked *(uint left, Fixed64 right) => checked(right * left);
        public static Fixed64 operator checked *(Fixed64 left, ulong right) => new(checked((long)((Int128)left.Raw * right)));
        public static Fixed64 operator checked *(ulong left, Fixed64 right) => checked(right * left);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 AddChecked(Fixed64 left, Fixed64 right) => new(checked(left.Raw + right.Raw));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 SubtractChecked(Fixed64 left, Fixed64 right) => new(checked(left.Raw - right.Raw));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 MultiplyChecked(Fixed64 left, Fixed64 right)
        {
            Int128 result = ((Int128)left.Raw * right.Raw) >> FractionalBits;

            return new(checked((long)result));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 DivideChecked(Fixed64 left, Fixed64 right)
        {
            Int128 result = ((Int128)left.Raw << FractionalBits) / right.Raw;

            return new(checked((long)result));
        }

        #endregion

        #region Comparison

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(Fixed64 left, Fixed64 right) => left.Raw == right.Raw;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(Fixed64 left, Fixed64 right) => left.Raw != right.Raw;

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
        public bool Equals(Fixed64 other) => Raw == other.Raw;

        public override bool Equals(object? obj) => obj is Fixed64 other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => unchecked((int)Raw * 397) ^ (int)(Raw >> 32);

        #endregion

        #region Casts

        public static implicit operator Fixed64(int value) => FromInt32(value);
        public static explicit operator Fixed64(uint value) => FromUInt32(value);

        public static explicit operator Fixed64(long value) => FromInt64(value);
        public static explicit operator Fixed64(ulong value) => FromUInt64(value);
        public static explicit operator Fixed64(float value) => FromSingle(value);
        public static explicit operator Fixed64(double value) => FromDouble(value);
        public static explicit operator Fixed64(decimal value) => FromDecimal(value);

        public static explicit operator long(Fixed64 value) => value.ToInt64();
        public static explicit operator ulong(Fixed64 value) => value.ToUInt64();
        public static explicit operator float(Fixed64 value) => value.ToSingle();
        public static explicit operator double(Fixed64 value) => value.ToDouble();
        public static explicit operator decimal(Fixed64 value) => value.ToDecimal();

        public static explicit operator int(Fixed64 value) => value.ToInt32();
        public static explicit operator uint(Fixed64 value) => value.ToUInt32();
        public static explicit operator checked Fixed64(uint value) => new(checked((long)((Int128)value << FractionalBits)));
        public static explicit operator checked Fixed64(long value) => new(checked((long)((Int128)value << FractionalBits)));
        public static explicit operator checked Fixed64(ulong value) => new(checked((long)((Int128)value << FractionalBits)));

        #endregion

        #region Generic Math

        public static Fixed64 MinValueStatic => MinValue;
        public static Fixed64 MaxValueStatic => MaxValue;

        static Fixed64 IMinMaxValue<Fixed64>.MinValue => MinValue;
        static Fixed64 IMinMaxValue<Fixed64>.MaxValue => MaxValue;

        #endregion

        #region Parsing / Formatting

        public static Fixed64 Parse(string value, IFormatProvider? provider = null)
        {
            ArgumentNullException.ThrowIfNull(value);
            return Parse(value.AsSpan(), provider);
        }

        public static Fixed64 Parse(ReadOnlySpan<char> value, IFormatProvider? provider = null) =>
            FromParsedDecimal(decimal.Parse(value, NumberStyles.Float | NumberStyles.AllowThousands, provider));

        private static Fixed64 FromParsedDecimal(decimal value)
        {
            if (value < MinValue.ToDecimal() || value > MaxValue.ToDecimal()) throw new OverflowException();
            // Decimal text has enough significant digits to recover every Q32.32 raw value.
            return new(checked((long)decimal.Round(value * OneRaw, MidpointRounding.ToEven)));
        }

        public static bool TryParse(string? value, IFormatProvider? provider, out Fixed64 result) =>
            TryParse(value.AsSpan(), provider, out result);

        public static bool TryParse(string? value, out Fixed64 result) => TryParse(value, null, out result);
        public static bool TryParse(ReadOnlySpan<char> value, out Fixed64 result) => TryParse(value, null, out result);

        public override string ToString() => ToDecimal().ToString("G", CultureInfo.InvariantCulture);
        public string ToString(string? format, IFormatProvider? formatProvider) => ToDecimal().ToString(format, formatProvider);
        public string ToString(string? format) => ToDecimal().ToString(format, null);

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) =>
            ToDecimal().TryFormat(destination, out charsWritten, format, provider);

        public static bool TryParse(ReadOnlySpan<char> value, IFormatProvider? provider, out Fixed64 result)
        {
            if (decimal.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, provider, out decimal parsed))
            {
                if (parsed >= MinValue.ToDecimal() && parsed <= MaxValue.ToDecimal())
                {
                    result = FromParsedDecimal(parsed);
                    return true;
                }
            }

            result = Zero;
            return false;
        }

        #endregion
    }
}
