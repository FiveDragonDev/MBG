using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Core.DataTypes.Fixed
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public readonly struct Vector2F64 :
        IUnaryPlusOperators<Vector2F64, Vector2F64>, IUnaryNegationOperators<Vector2F64, Vector2F64>,
        IAdditionOperators<Vector2F64, Vector2F64, Vector2F64>, ISubtractionOperators<Vector2F64, Vector2F64, Vector2F64>,
        IEqualityOperators<Vector2F64, Vector2F64, bool>, IEquatable<Vector2F64>
    {
        #region Constants

        public const int ByteSize = 2 * ComponentByteSize;
        public const int ComponentByteSize = Fixed32.ByteSize;
        public const int ComponentBitSize = ComponentByteSize << 3;

        #endregion

        #region Values

        public static readonly Vector2F64 Zero = new(Fixed32.Zero);
        public static readonly Vector2F64 Half = new(Fixed32.Half);
        public static readonly Vector2F64 One = new(Fixed32.One);
        public static readonly Vector2F64 MinusOne = new(Fixed32.MinusOne);

        public static readonly Vector2F64 UnitX = new(Fixed32.One, Fixed32.Zero);
        public static readonly Vector2F64 UnitY = new(Fixed32.Zero, Fixed32.One);

        public static readonly Vector2F64 MinValue = new(Fixed32.MinValue);
        public static readonly Vector2F64 MaxValue = new(Fixed32.MaxValue);

        #endregion

        #region Properties

        public ulong Bits
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Pack(this);
        }

        public uint XBits => X.Bits;
        public uint YBits => Y.Bits;

        public int XRaw => X.Raw;
        public int YRaw => Y.Raw;

        public bool IsZero => (XBits | YBits) == 0;
        public bool HasNegativeComponent => (X.Raw | Y.Raw) < 0;
        public bool HasPositiveComponent => (X.Raw | Y.Raw) > 0;

        public bool IsInFirstQuadrant => X.Raw > 0 && Y.Raw > 0;
        public bool IsInSecondQuadrant => X.Raw < 0 && Y.Raw > 0;
        public bool IsInThirdQuadrant => (X.Raw & Y.Raw) < 0;
        public bool IsInFourthQuadrant => X.Raw > 0 && Y.Raw < 0;

        public bool IsOnXAxis => YBits == 0;
        public bool IsOnYAxis => XBits == 0;
        public bool IsOnAnyAxis => XBits == 0 || YBits == 0;

        public Fixed32 SqrLength => X * X + Y * Y;
        public Fixed32 Length => FixedMath.Sqrt(X * X + Y * Y);

        public Fixed64 SqrLength64 => (Fixed64)X * (Fixed64)X + (Fixed64)Y * (Fixed64)Y;
        public Fixed64 Length64 => FixedMath.Sqrt((Fixed64)X * (Fixed64)X + (Fixed64)Y * (Fixed64)Y);

        public float SqrLengthF => (float)X * (float)X + (float)Y * (float)Y;
        public float LengthF => MathF.Sqrt((float)X * (float)X + (float)Y * (float)Y);

        #endregion

        public Fixed32 X { get; }
        public Fixed32 Y { get; }

        #region Construction

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2F64(in ulong bits)
        {
            X = Fixed32.FromBits((uint)bits);
            Y = Fixed32.FromBits((uint)(bits >> ComponentBitSize));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2F64(Fixed32 x, Fixed32 y)
        {
            X = x;
            Y = y;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2F64(Fixed32 value)
        {
            X = value;
            Y = value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 Unpack(ulong value) => Unsafe.As<ulong, Vector2F64>(ref value);

        public static Vector2F64 FromInt32(in int x, in int y) =>
            new(Fixed32.FromInt32(in x), Fixed32.FromInt32(in y));

        public static Vector2F64 FromUInt32(in uint x, in uint y) =>
            new(Fixed32.FromUInt32(in x), Fixed32.FromUInt32(in y));

        public static Vector2F64 FromInt64(in long x, in long y) =>
            new(Fixed32.FromInt64(in x), Fixed32.FromInt64(in y));

        public static Vector2F64 FromSingle(in float x, in float y) =>
            new(Fixed32.FromSingle(in x), Fixed32.FromSingle(in y));

        public static Vector2F64 FromDouble(in double x, in double y) =>
            new(Fixed32.FromDouble(in x), Fixed32.FromDouble(in y));

        public static Vector2F64 FromSystemVector2(in Vector2 vector) => FromSingle(in vector.X, in vector.Y);

        public static Vector2F64 FromDoubleSaturating(in double x, in double y) =>
            new(Fixed32.FromDoubleSaturating(in x), Fixed32.FromDoubleSaturating(in y));

        #endregion

        #region Conversion

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Deconstruct(out Fixed32 x, out Fixed32 y) => (x, y) = (X, Y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong Pack(Vector2F64 value) => Unsafe.As<Vector2F64, ulong>(ref value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public (int X, int Y) ToInt32() => (X.ToInt32(), Y.ToInt32());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public (uint X, uint Y) ToUInt32() => (X.ToUInt32(), Y.ToUInt32());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public (long X, long Y) ToInt64() => (X.ToInt64(), Y.ToInt64());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public (float X, float Y) ToSingle() => (X.ToSingle(), Y.ToSingle());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public (double X, double Y) ToDouble() => (X.ToDouble(), Y.ToDouble());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2 ToSystemVector2() => new(X.ToSingle(), Y.ToSingle());

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2F64 ToVector2F64() => this;

        #endregion

        #region Arithmetic

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 operator +(Vector2F64 value) => value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 operator -(Vector2F64 value) => new(unchecked(-value.X), unchecked(-value.Y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 operator +(Vector2F64 left, Vector2F64 right) =>
            new(unchecked(left.X + right.X), unchecked(left.Y + right.Y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 operator -(Vector2F64 left, Vector2F64 right) =>
            new(unchecked(left.X - right.X), unchecked(left.Y - right.Y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 operator *(Vector2F64 left, int right) =>
            new(unchecked(left.X * right), unchecked(left.Y * right));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 operator *(int left, Vector2F64 right) => right * left;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 operator /(Vector2F64 left, int right) =>
            new(left.X / right, left.Y / right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 operator *(Vector2F64 left, Fixed32 right) =>
            new(left.X * right, left.Y * right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 operator *(Fixed32 left, Vector2F64 right) => right * left;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 operator /(Vector2F64 left, Fixed32 right) =>
            new(left.X / right, left.Y / right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 operator *(Vector2F64 left, float right)
        {
            var (X, Y) = left.ToDouble();
            return FromDoubleSaturating(X * right, Y * right);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 operator *(float left, Vector2F64 right) => right * left;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 operator /(Vector2F64 left, float right)
        {
            var (X, Y) = left.ToDouble();
            return FromDoubleSaturating(X / right, Y / right);
        }

        #endregion

        #region Checked arithmetic

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 AddChecked(Vector2F64 left, Vector2F64 right) =>
            new(checked(left.X + right.X), checked(left.Y + right.Y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 SubtractChecked(Vector2F64 left, Vector2F64 right) =>
            new(checked(left.X - right.X), checked(left.Y - right.Y));

        #endregion

        #region Comparison

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(Vector2F64 left, Vector2F64 right) => left.Bits == right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(Vector2F64 left, Vector2F64 right) => left.Bits != right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Vector2F64 other) => Bits == other.Bits;

        public override bool Equals(object? obj) => obj is Vector2F64 other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => X.Raw ^ Y.Raw;

        #endregion

        #region Casts

        public static implicit operator Vector2F64(in (int X, int Y) value) => FromInt32(in value.X, in value.Y);
        public static explicit operator Vector2F64(in (uint X, uint Y) value) => FromUInt32(in value.X, in value.Y);
        public static explicit operator Vector2F64(in (long X, long Y) value) => FromInt64(in value.X, in value.Y);
        public static explicit operator Vector2F64(in (float X, float Y) value) => FromSingle(in value.X, in value.Y);
        public static explicit operator Vector2F64(in (double X, double Y) value) => FromDouble(in value.X, in value.Y);
        public static explicit operator Vector2F64(in Vector2 value) => FromSystemVector2(in value);

        public static explicit operator (int X, int Y)(Vector2F64 value) => value.ToInt32();
        public static explicit operator (uint X, uint Y)(Vector2F64 value) => value.ToUInt32();
        public static explicit operator (long X, long Y)(Vector2F64 value) => value.ToInt64();
        public static explicit operator (float X, float Y)(Vector2F64 value) => value.ToSingle();
        public static explicit operator (double X, double Y)(Vector2F64 value) => value.ToDouble();
        public static explicit operator Vector2(Vector2F64 value) => value.ToSystemVector2();

        #endregion

        #region Math

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 Normalized(Vector2F64 value)
        {
            Fixed64 lengthSquared = value.SqrLength64;
            if (lengthSquared.Raw <= 0) return Zero;

            Fixed64 length = FixedMath.Sqrt(lengthSquared);
            if (length.Raw == 0) return Zero;

            return new((Fixed32)((Fixed64)value.X / length), (Fixed32)((Fixed64)value.Y / length));
        }
        public static void Normalize(ref Vector2F64 value) => value = Normalized(value);
        public Vector2F64 Normalized() => Normalized(this);

        public static (Fixed32 Cos, Fixed32 Sin) CosSin(Vector2F64 value)
        {
            var norm = Normalized(value);
            return (norm.X, norm.Y);
        }
        public static Fixed32 Cos(Vector2F64 value) => Normalized(value).X;
        public static Fixed32 Sin(Vector2F64 value) => Normalized(value).Y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Dot(Vector2F64 a, Vector2F64 b) => a.X * b.X + a.Y * b.Y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Cross(Vector2F64 a, Vector2F64 b) => a.X * b.Y - a.Y * b.X;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 Perpendicular(Vector2F64 value) => new(-value.Y, value.X);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 DistanceSquared(Vector2F64 a, Vector2F64 b)
        {
            Fixed64 dx = (Fixed64)a.X - (Fixed64)b.X;
            Fixed64 dy = (Fixed64)a.Y - (Fixed64)b.Y;

            return dx * dx + dy * dy;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Distance(Vector2F64 a, Vector2F64 b) => FixedMath.Sqrt(DistanceSquared(a, b));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 Project(Vector2F64 value, Vector2F64 onto)
        {
            Fixed32 denominator = Dot(onto, onto);
            if (denominator.IsZero) return Zero;

            Fixed32 scale = Dot(value, onto) / denominator;
            return onto * scale;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 Reflect(Vector2F64 direction, Vector2F64 normal)
        {
            Fixed32 factor = Fixed32.FromInt32(2) * Dot(direction, normal);
            return direction - normal * factor;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 ClampMagnitude(Vector2F64 value, Fixed32 maxLength)
        {
            if (maxLength.Raw < 0) throw new ArgumentOutOfRangeException(nameof(maxLength));

            Fixed64 sqrLength = value.SqrLength64;
            Fixed64 maxSquared = (Fixed64)maxLength * (Fixed64)maxLength;

            if (sqrLength <= maxSquared) return value;

            Fixed64 length = FixedMath.Sqrt(sqrLength);
            if (length.Raw == 0) return Zero;

            Fixed32 scale = (Fixed32)((Fixed64)maxLength / length);

            return value * scale;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 MoveTowards(Vector2F64 current, Vector2F64 target, Fixed32 maxDistanceDelta)
        {
            if (maxDistanceDelta.Raw < 0) throw new ArgumentOutOfRangeException(nameof(maxDistanceDelta));

            Vector2F64 delta = target - current;
            Fixed64 distanceSquared = delta.SqrLength64;
            Fixed64 maxSquared = (Fixed64)maxDistanceDelta * (Fixed64)maxDistanceDelta;

            if (distanceSquared <= maxSquared) return target;

            Fixed64 distance = FixedMath.Sqrt(distanceSquared);
            if (distance.Raw == 0) return target;

            Fixed32 scale = (Fixed32)((Fixed64)maxDistanceDelta / distance);

            return current + delta * scale;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 Lerp(Vector2F64 a, Vector2F64 b, Fixed32 t) => a + ((b - a) * t);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2F64 LerpClamped(Vector2F64 a, Vector2F64 b, Fixed32 t)
        {
            t = FixedMath.Clamp(t, Fixed32.Zero, Fixed32.One);
            return Lerp(a, b, t);
        }

        #endregion

        #region Parsing / Formatting

        public override string ToString() => $"({X}, {Y})";

        #endregion
    }
}
