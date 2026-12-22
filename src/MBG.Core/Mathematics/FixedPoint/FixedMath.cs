using MBG.Core.Mathematics.Vectors;
using System.Runtime.CompilerServices;

using MBG.Core.Mathematics.Normalized;

namespace MBG.Core.Mathematics.FixedPoint
{
    /// <summary>Common operations for fixed-point values.</summary>
    public static class FixedMath
    {
        #region Fixed32

        public static readonly Fixed32 PI32 = Fixed32.FromDouble(Math.PI);
        public static readonly Fixed32 Tau32 = Fixed32.FromDouble(Math.Tau);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Abs(Fixed32 value) => new(Math.Abs(value.Raw));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Min(Fixed32 left, Fixed32 right) => left.Raw < right.Raw ? left : right;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Max(Fixed32 left, Fixed32 right) => left.Raw > right.Raw ? left : right;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Clamp(Fixed32 value, Fixed32 min, Fixed32 max)
        {
            if (min.Raw > max.Raw) throw new ArgumentException("must be less than or equal to max.");

            return value.Raw < min.Raw ? min : value.Raw > max.Raw ? max : value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Sign(Fixed32 value) => Math.Sign(value.Raw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Floor(Fixed32 value) => Fixed32.FromRaw((int)((uint)value.Raw & Fixed32.IntegerPartMask));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Ceiling(Fixed32 value)
        {
            int raw = value.Raw;
            int remainder = raw & (Fixed32.OneRaw - 1);
            if (remainder == 0) return value;

            int integer = raw & unchecked((int)Fixed32.IntegerPartMask);

            long candidate = (long)integer + Fixed32.OneRaw;
            if (candidate > int.MaxValue) return Fixed32.MaxValue;
            return new((int)candidate);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Truncate(Fixed32 value) => new(value.Raw / Fixed32.OneRaw * Fixed32.OneRaw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Fraction(Fixed32 value) => new(value.Raw % Fixed32.OneRaw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Round(Fixed32 value)
        {
            int raw = value.Raw;

            int integer = raw / Fixed32.OneRaw;
            int fraction = Math.Abs(raw % Fixed32.OneRaw);

            if (fraction >= Fixed32.HalfRaw) integer += raw < 0 ? -1 : 1;

            return integer > short.MaxValue ? Fixed32.MaxValue : Fixed32.FromInt32(integer);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Lerp(Fixed32 a, Fixed32 b, Norm16 t) =>
            Fixed32.FromRaw((int)(((long)a.Raw * (Norm16.OneRaw - t.Bits) + (long)b.Raw * t.Bits) / Norm16.OneRaw));

        /// <summary>Interpolates with exact endpoints, truncating the weighted result toward zero.</summary>
        public static Fixed64 Lerp(Fixed64 a, Fixed64 b, Norm16 t) =>
            Fixed64.FromRaw((long)(((Int128)a.Raw * (Norm16.OneRaw - t.Bits) + (Int128)b.Raw * t.Bits) / Norm16.OneRaw));

        public static Fixed32 Lerp(Fixed32 a, Fixed32 b, Fixed32 t)
        {
            long delta = (long)b.Raw - a.Raw;

            return new(unchecked(a.Raw + (int)((delta * t.Raw) >> Fixed32.FractionalBits)));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 MoveTowards(Fixed32 current, Fixed32 target, Fixed32 maxDelta)
        {
            if (maxDelta.Raw < 0) throw new ArgumentOutOfRangeException(nameof(maxDelta));

            long delta = (long)target.Raw - current.Raw;

            if (Math.Abs(delta) <= maxDelta.Raw) return target;

            return new(current.Raw + (delta < 0 ? -maxDelta.Raw : maxDelta.Raw));
        }

        public static Fixed32 Sqrt(Fixed32 value)
        {
            if (value.Raw < 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (value.Raw == 0) return Fixed32.Zero;
            return Fixed32.FromRaw((int)SqrtRaw((ulong)value.Raw << Fixed32.FractionalBits));
        }

        #endregion

        #region Fixed64

        public static readonly Fixed64 PI64 = Fixed64.FromDouble(Math.PI);
        public static readonly Fixed64 Tau64 = Fixed64.FromDouble(Math.Tau);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Abs(Fixed64 value) => new(Math.Abs(value.Raw));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Min(Fixed64 left, Fixed64 right) => left.Raw < right.Raw ? left : right;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Max(Fixed64 left, Fixed64 right) => left.Raw > right.Raw ? left : right;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Clamp(Fixed64 value, Fixed64 min, Fixed64 max)
        {
            if (min.Raw > max.Raw) throw new ArgumentException("must be less than or equal to max.");

            return value.Raw < min.Raw ? min : value.Raw > max.Raw ? max : value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Sign(Fixed64 value) => Math.Sign(value.Raw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Floor(Fixed64 value) => Fixed64.FromRaw((int)((uint)value.Raw & Fixed64.IntegerPartMask));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Ceiling(Fixed64 value)
        {
            long raw = value.Raw;
            long remainder = raw & (Fixed64.OneRaw - 1);
            if (remainder == 0) return value;

            long integer = raw & unchecked((long)Fixed64.IntegerPartMask);

            if (integer == (long.MaxValue & unchecked((long)Fixed64.IntegerPartMask))) return Fixed64.MaxValue;
            return new(integer + Fixed64.OneRaw);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Truncate(Fixed64 value) => new(value.Raw / Fixed64.OneRaw * Fixed64.OneRaw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Fraction(Fixed64 value) => new(value.Raw % Fixed64.OneRaw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Round(Fixed64 value)
        {
            long raw = value.Raw;

            long integer = raw / Fixed64.OneRaw;
            long fraction = Math.Abs(raw % Fixed64.OneRaw);

            if (fraction >= Fixed64.HalfRaw) integer += raw < 0 ? -1 : 1;

            return integer > int.MaxValue ? Fixed64.MaxValue : Fixed64.FromInt64(integer);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Lerp(Fixed64 a, Fixed64 b, Fixed64 t)
        {
            Int128 delta = (Int128)b.Raw - a.Raw;

            return new(unchecked(a.Raw + (long)((delta * t.Raw) >> Fixed64.FractionalBits)));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 MoveTowards(Fixed64 current, Fixed64 target, Fixed64 maxDelta)
        {
            if (maxDelta.Raw < 0) throw new ArgumentOutOfRangeException(nameof(maxDelta));

            Int128 delta = (Int128)target.Raw - current.Raw;

            if (Int128.Abs(delta) <= maxDelta.Raw) return target;

            return new(current.Raw + (delta < 0 ? -maxDelta.Raw : maxDelta.Raw));
        }

        public static Fixed64 Sqrt64Fast(Fixed64 value)
        {
            if (value.Raw < 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (value.Raw == 0) return Fixed64.Zero;
            return Fixed64.FromRaw((long)(Math.Sqrt(value.Raw * Fixed64.EpsilonD) * Fixed64.OneRaw));
        }
        public static Fixed64 Sqrt(Fixed64 value)
        {
            if (value.Raw < 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (value.Raw == 0) return Fixed64.Zero;

            return new((long)SqrtRaw((UInt128)(ulong)value.Raw << Fixed64.FractionalBits));
        }

        internal static ulong SqrtRaw(UInt128 value)
        {
            ulong root = (ulong)Math.Sqrt((double)value);
            while ((UInt128)root * root > value) root--;
            while ((UInt128)(root + 1) * (root + 1) <= value) root++;
            return root;
        }

        #endregion

        #region Vector2F64

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 Min(Vec2Fix32 a, Vec2Fix32 b) => new(Min(a.X, b.X), Min(a.Y, b.Y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vec2Fix32 Max(Vec2Fix32 a, Vec2Fix32 b) => new(Max(a.X, b.X), Max(a.Y, b.Y));

        #endregion
    }
}
