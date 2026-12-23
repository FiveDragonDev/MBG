using MBG.Core.Mathematics.Angles;
using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Normalized;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Core.Mathematics.Vectors
{
    /// <summary>A two-dimensional vector with 16.16 fixed-point components.</summary>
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

        public bool IsZero => (X.Raw | Y.Raw) == 0;

        /// <summary>Direction in [0, one turn); zero has angle zero. Uses floating-point atan2.</summary>
        public Angle32 Angle => Angle32.FromRadians(Math.Atan2(Y.Raw, X.Raw));

        public Fixed32 this[int index] => index switch
        {
            0 => X,
            1 => Y,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
        public bool HasNegativeComponent => (X.Raw | Y.Raw) < 0;
        public bool HasPositiveComponent => X.Raw > 0 || Y.Raw > 0;

        public bool IsInFirstQuadrant => X.Raw > 0 && Y.Raw > 0;
        public bool IsInSecondQuadrant => X.Raw < 0 && Y.Raw > 0;
        public bool IsInThirdQuadrant => (X.Raw & Y.Raw) < 0;
        public bool IsInFourthQuadrant => X.Raw > 0 && Y.Raw < 0;

        public bool IsOnXAxis => Y.Raw == 0;
        public bool IsOnYAxis => X.Raw == 0;
        public bool IsOnAnyAxis => X.Raw == 0 || Y.Raw == 0;

        public Fixed32 SqrLength
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => X * X + Y * Y;
        }
        public Fixed32 Length
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Fixed32.FromRaw(checked((int)(Length64.Raw >> 16)));
        }

        public Fixed64 SqrLength64
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                long x = X.Raw, y = Y.Raw;
                return Fixed64.FromRaw(checked(x * x + y * y));
            }
        }
        public Fixed64 Length64
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                long x = X.Raw, y = Y.Raw;
                UInt128 squared = (UInt128)(x * x) + (ulong)(y * y);
                return Fixed64.FromRaw((long)FixedMath.SqrtRaw(squared << 32));
            }
        }
        public Fixed64 Length64Fast
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                long x = X.Raw, y = Y.Raw;
                double squared = (double)x * x + (double)y * y;
                return Fixed64.FromRaw((long)(Math.Sqrt(squared) * Fixed32.OneRaw));
            }
        }

        public float SqrLengthF => (float)X * (float)X + (float)Y * (float)Y;
        public float LengthF => MathF.Sqrt((float)X * (float)X + (float)Y * (float)Y);

        #endregion

        public Fixed32 X { get; }
        public Fixed32 Y { get; }

        #region Construction

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vec2Fix32(ulong bits) => this = Unsafe.BitCast<ulong, Vec2Fix32>(bits);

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
        public static Vec2Fix32 Unpack(ulong value) => Unsafe.BitCast<ulong, Vec2Fix32>(value);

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
        public static ulong Pack(Vec2Fix32 value) => Unsafe.BitCast<Vec2Fix32, ulong>(value);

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

        public static Vec2Fix32 operator *(Vec2Fix32 left, long right) => new(left.X * right, left.Y * right);
        public static Vec2Fix32 operator *(long left, Vec2Fix32 right) => right * left;
        public static Vec2Fix32 operator /(Vec2Fix32 left, long right) => new(left.X / right, left.Y / right);
        public static Vec2Fix32 operator *(Vec2Fix32 left, uint right) => new(left.X * right, left.Y * right);
        public static Vec2Fix32 operator *(uint left, Vec2Fix32 right) => right * left;
        public static Vec2Fix32 operator /(Vec2Fix32 left, uint right) => new(left.X / right, left.Y / right);
        public static Vec2Fix32 operator *(Vec2Fix32 left, ulong right) => new(left.X * right, left.Y * right);
        public static Vec2Fix32 operator *(ulong left, Vec2Fix32 right) => right * left;
        public static Vec2Fix32 operator /(Vec2Fix32 left, ulong right) => new(left.X / right, left.Y / right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator *(Vec2Fix32 left, Fixed32 right) =>
            new(left.X * right, left.Y * right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator *(Fixed32 left, Vec2Fix32 right) => right * left;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 operator /(Vec2Fix32 left, Fixed32 right) =>
            new(left.X / right, left.Y / right);

        /// <summary>Scales in Q32.32, then narrows components with overflow checking.</summary>
        public static Vec2Fix32 operator *(Vec2Fix32 left, Fixed64 right) =>
            new(checked((Fixed32)(left.X * right)), checked((Fixed32)(left.Y * right)));

        public static Vec2Fix32 operator *(Fixed64 left, Vec2Fix32 right) => right * left;

        public static Vec2Fix32 operator /(Vec2Fix32 left, Fixed64 right) =>
            new(checked((Fixed32)(left.X / right)), checked((Fixed32)(left.Y / right)));

        public static Vec2Fix32 operator *(Vec2Fix32 left, double right) => new(left.X * right, left.Y * right);
        public static Vec2Fix32 operator *(double left, Vec2Fix32 right) => right * left;
        public static Vec2Fix32 operator /(Vec2Fix32 left, double right) => new(left.X / right, left.Y / right);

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

        public static Vec2Fix32 operator checked -(Vec2Fix32 value) => new(checked(-value.X), checked(-value.Y));
        public static Vec2Fix32 operator checked +(Vec2Fix32 left, Vec2Fix32 right) => AddChecked(left, right);
        public static Vec2Fix32 operator checked -(Vec2Fix32 left, Vec2Fix32 right) => SubtractChecked(left, right);
        public static Vec2Fix32 operator checked *(Vec2Fix32 left, Fixed32 right) => new(checked(left.X * right), checked(left.Y * right));
        public static Vec2Fix32 operator checked *(Fixed32 left, Vec2Fix32 right) => checked(right * left);
        public static Vec2Fix32 operator checked /(Vec2Fix32 left, Fixed32 right) => new(checked(left.X / right), checked(left.Y / right));
        public static Vec2Fix32 operator checked *(Vec2Fix32 left, int right) => new(checked(left.X * right), checked(left.Y * right));
        public static Vec2Fix32 operator checked *(int left, Vec2Fix32 right) => checked(right * left);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 AddChecked(Vec2Fix32 left, Vec2Fix32 right) =>
            new(Fixed32.AddChecked(left.X, right.X), Fixed32.AddChecked(left.Y, right.Y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 SubtractChecked(Vec2Fix32 left, Vec2Fix32 right) =>
            new(Fixed32.SubtractChecked(left.X, right.X), Fixed32.SubtractChecked(left.Y, right.Y));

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

        /// <summary>Full Q32.32 product sum; throws if the result exceeds Fixed64.</summary>
        public static Fixed64 Dot64(Vec2Fix32 a, Vec2Fix32 b) => Fixed64.FromRaw(
            checked((long)((Int128)a.X.Raw * b.X.Raw + (Int128)a.Y.Raw * b.Y.Raw)));

        public static Fixed64 Cross64(Vec2Fix32 a, Vec2Fix32 b) => Fixed64.FromRaw(
            checked((long)((Int128)a.X.Raw * b.Y.Raw - (Int128)a.Y.Raw * b.X.Raw)));

        public static Vec2Fix32 Min(Vec2Fix32 a, Vec2Fix32 b) =>
            new(Fixed32.FromRaw(Math.Min(a.X.Raw, b.X.Raw)), Fixed32.FromRaw(Math.Min(a.Y.Raw, b.Y.Raw)));

        public static Vec2Fix32 Max(Vec2Fix32 a, Vec2Fix32 b) =>
            new(Fixed32.FromRaw(Math.Max(a.X.Raw, b.X.Raw)), Fixed32.FromRaw(Math.Max(a.Y.Raw, b.Y.Raw)));

        /// <summary>Rotates counter-clockwise using floating-point trigonometry; checks component range.</summary>
        public static Vec2Fix32 Rotate(Vec2Fix32 value, Angle32 angle)
        {
            // Cardinal rotations are exact, including at the representable range boundaries.
            if (angle == Angle32.Zero) return value;
            if (angle == Angle32.QuarterTurn) return new(checked(-value.Y), value.X);
            if (angle == Angle32.HalfTurn) return checked(-value);
            if (angle == Angle32.ThreeQuarterTurn) return new(value.Y, checked(-value.X));
            var (sin, cos) = Angle32.SinCos(angle);
            double x = value.X.ToDouble(), y = value.Y.ToDouble();
            return FromDouble(x * cos - y * sin, x * sin + y * cos);
        }

        public static Vec2Fix32 Lerp(Vec2Fix32 a, Vec2Fix32 b, Norm16 t) =>
            new(FixedMath.Lerp(a.X, b.X, t), FixedMath.Lerp(a.Y, b.Y, t));

        /// <summary>Returns a unit vector in the same direction, or <see cref="Zero"/> for zero.</summary>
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
            return Fixed64.FromRaw(checked(dx * dx + dy * dy));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Distance(Vec2Fix32 a, Vec2Fix32 b)
        {
            long dx = (long)a.X.Raw - b.X.Raw, dy = (long)a.Y.Raw - b.Y.Raw;
            UInt128 squared = (UInt128)((Int128)dx * dx) + (UInt128)((Int128)dy * dy);
            return Fixed64.FromRaw((long)FixedMath.SqrtRaw(squared << 32));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 DistanceFast(Vec2Fix32 a, Vec2Fix32 b)
        {
            double dx = (long)a.X.Raw - b.X.Raw, dy = (long)a.Y.Raw - b.Y.Raw;
            return Fixed64.FromRaw((long)(Math.Sqrt(dx * dx + dy * dy) * Fixed32.OneRaw));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 Project(Vec2Fix32 value, Vec2Fix32 onto)
        {
            long x = onto.X.Raw, y = onto.Y.Raw;
            Int128 denominator = (Int128)x * x + (Int128)y * y;
            if (denominator == 0) return Zero;
            Int128 numerator = (Int128)value.X.Raw * x + (Int128)value.Y.Raw * y;
            return new(Fixed32.FromRaw(checked((int)(x * numerator / denominator))),
                Fixed32.FromRaw(checked((int)(y * numerator / denominator))));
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

            return MoveTowards(Zero, value, maxLength);
        }

        /// <summary>Moves <paramref name="current"/> toward <paramref name="target"/> by at most the given distance.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 MoveTowards(Vec2Fix32 current, Vec2Fix32 target, Fixed32 maxDistanceDelta)
        {
            if (maxDistanceDelta.Raw < 0) throw new ArgumentOutOfRangeException(nameof(maxDistanceDelta));

            long dx = (long)target.X.Raw - current.X.Raw;
            long dy = (long)target.Y.Raw - current.Y.Raw;
            UInt128 squared = (UInt128)((Int128)dx * dx) + (UInt128)((Int128)dy * dy);
            ulong maxSquared = (ulong)((long)maxDistanceDelta.Raw * maxDistanceDelta.Raw);
            if (squared <= maxSquared) return target;
            ulong length = FixedMath.SqrtRaw(squared << 32);
            Int128 numerator = (Int128)maxDistanceDelta.Raw << 16;
            return new(Fixed32.FromRaw((int)(current.X.Raw + dx * numerator / length)),
                Fixed32.FromRaw((int)(current.Y.Raw + dy * numerator / length)));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 Lerp(Vec2Fix32 a, Vec2Fix32 b, Fixed32 t) =>
            new(FixedMath.Lerp(a.X, b.X, t), FixedMath.Lerp(a.Y, b.Y, t));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 LerpClamped(Vec2Fix32 a, Vec2Fix32 b, Fixed32 t)
        {
            t = FixedMath.Clamp(t, Fixed32.Zero, Fixed32.One);
            return Lerp(a, b, t);
        }

        #endregion

        #region Parsing / Formatting

        public override string ToString() => ToString("G", CultureInfo.InvariantCulture);
        public string ToString(string? format, IFormatProvider? provider) => $"({X.ToString(format, provider)}, {Y.ToString(format, provider)})";
        public string ToString(string? format) => ToString(format, null);

        #endregion
    }
}
