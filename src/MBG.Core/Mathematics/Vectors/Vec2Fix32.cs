using MBG.Core.Mathematics.Angles;
using MBG.Core.Mathematics.FixedPoint;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Core.Mathematics.Vectors
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public readonly struct Vec2Fix32 :
        IUnaryPlusOperators<Vec2Fix32, Vec2Fix32>, IUnaryNegationOperators<Vec2Fix32, Vec2Fix32>,
        IAdditionOperators<Vec2Fix32, Vec2Fix32, Vec2Fix32>, ISubtractionOperators<Vec2Fix32, Vec2Fix32, Vec2Fix32>,
        IEqualityOperators<Vec2Fix32, Vec2Fix32, bool>, IEquatable<Vec2Fix32>
    {
        #region Constants

        public const int ByteSize = 2 * ComponentByteSize;
        public const int ComponentByteSize = Fixed32.ByteSize;
        public const int ComponentBitSize = ComponentByteSize << 3;

        #endregion

        #region Values

        public static readonly Vec2Fix32 Zero = new(Fixed32.Zero);
        public static readonly Vec2Fix32 Half = new(Fixed32.Half);
        public static readonly Vec2Fix32 One = new(Fixed32.One);
        public static readonly Vec2Fix32 MinusOne = new(Fixed32.MinusOne);

        public static readonly Vec2Fix32 UnitX = new(Fixed32.One, Fixed32.Zero);
        public static readonly Vec2Fix32 UnitY = new(Fixed32.Zero, Fixed32.One);

        public static readonly Vec2Fix32 MinValue = new(Fixed32.MinValue);
        public static readonly Vec2Fix32 MaxValue = new(Fixed32.MaxValue);

        #endregion

        #region Properties

        public ulong Bits
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Pack(this);
        }

        public bool IsZero => (X.Bits | Y.Bits) == 0;
        public bool HasNegativeComponent => (X.Raw | Y.Raw) < 0;
        public bool HasPositiveComponent => X.Raw > 0 || Y.Raw > 0;

        public bool IsInFirstQuadrant => X.Raw > 0 && Y.Raw > 0;
        public bool IsInSecondQuadrant => X.Raw < 0 && Y.Raw > 0;
        public bool IsInThirdQuadrant => (X.Raw & Y.Raw) < 0;
        public bool IsInFourthQuadrant => X.Raw > 0 && Y.Raw < 0;

        public bool IsOnXAxis => Y.Bits == 0;
        public bool IsOnYAxis => X.Bits == 0;
        public bool IsOnAnyAxis => X.Bits == 0 || Y.Bits == 0;

        public Fixed32 SqrLength
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => X * X + Y * Y;
        }
        public Fixed32 Length
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => FixedMath.Sqrt(X * X + Y * Y);
        }

        public Fixed64 SqrLength64
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                long x = X.Raw, y = Y.Raw;
                return Fixed64.FromRaw(x * x + y * y);
            }
        }
        public Fixed64 Length64
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                long x = X.Raw, y = Y.Raw;
                return FixedMath.Sqrt(Fixed64.FromRaw(x * x + y * y));
            }
        }
        public Fixed64 Length64Fast
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                long x = X.Raw, y = Y.Raw;
                return FixedMath.Sqrt64Fast(Fixed64.FromRaw(x * x + y * y));
            }
        }

        public float SqrLengthF => (float)X * (float)X + (float)Y * (float)Y;
        public float LengthF => MathF.Sqrt((float)X * (float)X + (float)Y * (float)Y);

        #endregion

        public Fixed32 X { get; }
        public Fixed32 Y { get; }

        #region Construction

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vec2Fix32(ulong bits) => (X, Y) = Unsafe.As<ulong, Vec2Fix32>(ref bits);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vec2Fix32(Fixed32 x, Fixed32 y)
        {
            X = x;
            Y = y;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vec2Fix32(Fixed32 value)
        {
            X = value;
            Y = value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 Unpack(ulong value) => Unsafe.As<ulong, Vec2Fix32>(ref value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 FromInt32(int x, int y) =>
            new(Fixed32.FromInt32(x), Fixed32.FromInt32(y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 FromUInt32(uint x, uint y) =>
            new(Fixed32.FromUInt32(x), Fixed32.FromUInt32(y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 FromInt64(long x, long y) =>
            new(Fixed32.FromInt64(x), Fixed32.FromInt64(y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 FromSingle(float x, float y) =>
            new(Fixed32.FromSingle(x), Fixed32.FromSingle(y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 FromDouble(double x, double y) =>
            new(Fixed32.FromDouble(x), Fixed32.FromDouble(y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 FromSystemVector2(Vector2 vector) => FromSingle(vector.X, vector.Y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 FromDoubleSaturating(double x, double y) =>
            new(Fixed32.FromDoubleSaturating(x), Fixed32.FromDoubleSaturating(y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 FromPolar(Fixed32 length, Angle32 angle)
        {
            var (sin, cos) = Angle32.SinCos(angle);
            return (Vec2Fix32)((double)length * cos, (double)length * sin);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 FromAngle(Angle32 angle)
        {
            var (sin, cos) = Angle32.SinCos(angle);
            return (Vec2Fix32)(cos, sin);
        }

        #endregion

        #region Conversion

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Deconstruct(out Fixed32 x, out Fixed32 y) => (x, y) = (X, Y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong Pack(Vec2Fix32 value) => Unsafe.As<Vec2Fix32, ulong>(ref value);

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
        public Vec2Fix32 ToVec2Fix32() => this;

        #endregion

        #region Arithmetic

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator +(Vec2Fix32 value) => value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator -(Vec2Fix32 value) => new(unchecked(-value.X), unchecked(-value.Y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator +(Vec2Fix32 left, Vec2Fix32 right) =>
            new(unchecked(left.X + right.X), unchecked(left.Y + right.Y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator -(Vec2Fix32 left, Vec2Fix32 right) =>
            new(unchecked(left.X - right.X), unchecked(left.Y - right.Y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator *(Vec2Fix32 left, int right) =>
            new(unchecked(left.X * right), unchecked(left.Y * right));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator *(int left, Vec2Fix32 right) => right * left;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator /(Vec2Fix32 left, int right) =>
            new(left.X / right, left.Y / right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator *(Vec2Fix32 left, Fixed32 right) =>
            new(left.X * right, left.Y * right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator *(Fixed32 left, Vec2Fix32 right) => right * left;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator /(Vec2Fix32 left, Fixed32 right) =>
            new(left.X / right, left.Y / right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator *(Vec2Fix32 left, float right) =>
            new(left.X * right, left.Y * right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator *(float left, Vec2Fix32 right) => right * left;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator /(Vec2Fix32 left, float right) =>
            new(left.X / right, left.Y / right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 ShRBits(Vec2Fix32 value, int shift) =>
            new(Fixed32.ShRBits(value.X, shift), Fixed32.ShRBits(value.Y, shift));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 ShLBits(Vec2Fix32 value, int shift) =>
            new(Fixed32.ShLBits(value.X, shift), Fixed32.ShLBits(value.Y, shift));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 ShRRaw(Vec2Fix32 value, int shift) =>
            new(Fixed32.ShRRaw(value.X, shift), Fixed32.ShRRaw(value.Y, shift));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 ShLRaw(Vec2Fix32 value, int shift) =>
            new(Fixed32.ShLRaw(value.X, shift), Fixed32.ShLRaw(value.Y, shift));

        #endregion

        #region Checked arithmetic

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 AddChecked(Vec2Fix32 left, Vec2Fix32 right) =>
            new(checked(left.X + right.X), checked(left.Y + right.Y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 SubtractChecked(Vec2Fix32 left, Vec2Fix32 right) =>
            new(checked(left.X - right.X), checked(left.Y - right.Y));

        #endregion

        #region Comparison

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(Vec2Fix32 left, Vec2Fix32 right) => left.Bits == right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(Vec2Fix32 left, Vec2Fix32 right) => left.Bits != right.Bits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Vec2Fix32 other) => Bits == other.Bits;

        public override bool Equals(object? obj) => obj is Vec2Fix32 other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => X.Raw * 397 ^ Y.Raw;

        #endregion

        #region Casts

        public static explicit operator Vec2Fix32((int X, int Y) value) => FromInt32(value.X, value.Y);
        public static explicit operator Vec2Fix32((uint X, uint Y) value) => FromUInt32(value.X, value.Y);
        public static explicit operator Vec2Fix32((long X, long Y) value) => FromInt64(value.X, value.Y);
        public static explicit operator Vec2Fix32((float X, float Y) value) => FromSingle(value.X, value.Y);
        public static explicit operator Vec2Fix32((double X, double Y) value) => FromDouble(value.X, value.Y);
        public static explicit operator Vec2Fix32(Vector2 value) => FromSystemVector2(value);

        public static explicit operator (int X, int Y)(Vec2Fix32 value) => value.ToInt32();
        public static explicit operator (uint X, uint Y)(Vec2Fix32 value) => value.ToUInt32();
        public static explicit operator (long X, long Y)(Vec2Fix32 value) => value.ToInt64();
        public static explicit operator (float X, float Y)(Vec2Fix32 value) => value.ToSingle();
        public static explicit operator (double X, double Y)(Vec2Fix32 value) => value.ToDouble();
        public static explicit operator Vector2(Vec2Fix32 value) => value.ToSystemVector2();

        #endregion

        #region Math

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 Normalized(Vec2Fix32 value)
        {
            double x = value.X.Raw * Fixed32.EpsilonD;
            double y = value.Y.Raw * Fixed32.EpsilonD;
            double lenSq = x * x + y * y;
            if (lenSq <= 0) return Zero;
            double invLen = 1.0 / Math.Sqrt(lenSq);
            return new(Fixed32.FromDouble(x * invLen), Fixed32.FromDouble(y * invLen));
        }
        public static void Normalize(ref Vec2Fix32 value) => value = Normalized(value);

        public Vec2Fix32 Normalized() => Normalized(this);

        public static (Fixed32 Sin, Fixed32 Cos) SinCos(Vec2Fix32 value)
        {
            var norm = Normalized(value);
            return (norm.Y, norm.X);
        }
        public static Fixed32 Cos(Vec2Fix32 value) => Normalized(value).X;
        public static Fixed32 Sin(Vec2Fix32 value) => Normalized(value).Y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Dot(Vec2Fix32 a, Vec2Fix32 b) => a.X * b.X + a.Y * b.Y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Cross(Vec2Fix32 a, Vec2Fix32 b) => a.X * b.Y - a.Y * b.X;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 Perpendicular(Vec2Fix32 value) => new(-value.Y, value.X);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 DistanceSquared(Vec2Fix32 a, Vec2Fix32 b)
        {
            long dx = a.X.Raw - (long)b.X.Raw;
            long dy = a.Y.Raw - (long)b.Y.Raw;
            return Fixed64.FromRaw(dx * dx + dy * dy);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Distance(Vec2Fix32 a, Vec2Fix32 b) => FixedMath.Sqrt(DistanceSquared(a, b));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 DistanceFast(Vec2Fix32 a, Vec2Fix32 b) => FixedMath.Sqrt64Fast(DistanceSquared(a, b));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 Project(Vec2Fix32 value, Vec2Fix32 onto)
        {
            Fixed32 denominator = Dot(onto, onto);
            if (denominator.IsZero) return Zero;

            Fixed32 scale = Dot(value, onto) / denominator;
            return onto * scale;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 Reflect(Vec2Fix32 direction, Vec2Fix32 normal)
        {
            Fixed32 factor = Fixed32.FromInt32(2) * Dot(direction, normal);
            return direction - normal * factor;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 ClampMagnitude(Vec2Fix32 value, Fixed32 maxLength)
        {
            if (maxLength.Raw < 0) throw new ArgumentOutOfRangeException(nameof(maxLength));

            Fixed64 sqrLength = value.SqrLength64;
            Fixed64 maxSquared = Fixed64.FromRaw(maxLength.Raw * maxLength.Raw);

            if (sqrLength <= maxSquared) return value;

            Fixed64 length = FixedMath.Sqrt(sqrLength);
            if (length.Raw == 0) return Zero;

            Fixed32 scale = (Fixed32)((Fixed64)maxLength / length);

            return value * scale;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 MoveTowards(Vec2Fix32 current, Vec2Fix32 target, Fixed32 maxDistanceDelta)
        {
            if (maxDistanceDelta.Raw < 0) throw new ArgumentOutOfRangeException(nameof(maxDistanceDelta));

            Vec2Fix32 delta = target - current;
            Fixed64 distanceSquared = delta.SqrLength64;
            Fixed64 maxSquared = (Fixed64)maxDistanceDelta * (Fixed64)maxDistanceDelta;

            if (distanceSquared <= maxSquared) return target;

            Fixed64 distance = FixedMath.Sqrt(distanceSquared);
            if (distance.Raw == 0) return target;

            Fixed32 scale = (Fixed32)((Fixed64)maxDistanceDelta / distance);

            return current + delta * scale;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 Lerp(Vec2Fix32 a, Vec2Fix32 b, Fixed32 t) => a + ((b - a) * t);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 LerpClamped(Vec2Fix32 a, Vec2Fix32 b, Fixed32 t)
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
