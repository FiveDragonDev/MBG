using System.Runtime.CompilerServices;

namespace MBG.Core.DataTypes.Fixed
{
    public static class FixedMath
    {
        #region Fixed32

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Abs(in Fixed32 value) => value.Raw < 0 ? -value : value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Min(in Fixed32 left, in Fixed32 right) => left.Raw < right.Raw ? left : right;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Max(in Fixed32 left, in Fixed32 right) => left.Raw > right.Raw ? left : right;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Clamp(in Fixed32 value, in Fixed32 min, in Fixed32 max)
        {
            if (min.Raw > max.Raw) throw new ArgumentException("min must be less than or equal to max.");

            return value.Raw < min.Raw ? min : value.Raw > max.Raw ? max : value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Sign(in Fixed32 value) => Math.Sign(value.Raw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Floor(in Fixed32 value)
        {
            int raw = value.Raw;
            int remainder = raw & (Fixed32.OneRaw - 1);
            if (remainder == 0) return value;

            int integer = raw & unchecked((int)Fixed32.IntegerPartMask);
            return new(integer);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Ceiling(in Fixed32 value)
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
        public static Fixed32 Truncate(in Fixed32 value) => new(value.Raw / Fixed32.OneRaw * Fixed32.OneRaw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Fraction(in Fixed32 value) => new(value.Raw % Fixed32.OneRaw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Round(in Fixed32 value)
        {
            int raw = value.Raw;

            int integer = raw / Fixed32.OneRaw;
            int fraction = Math.Abs(raw % Fixed32.OneRaw);

            if (fraction >= Fixed32.HalfRaw) integer += raw < 0 ? -1 : 1;

            return Fixed32.FromInt32(integer);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 Lerp(in Fixed32 a, in Fixed32 b, in Fixed32 t)
        {
            long delta = (long)b.Raw - a.Raw;

            return new(unchecked(a.Raw + (int)((delta * t.Raw) >> Fixed32.FractionalBits)));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed32 MoveTowards(in Fixed32 current, in Fixed32 target, in Fixed32 maxDelta)
        {
            if (maxDelta.Raw < 0) throw new ArgumentOutOfRangeException(nameof(maxDelta));

            long delta = target.Raw - current.Raw;

            if (Math.Abs(delta) <= maxDelta.Raw) return target;

            return new(current.Raw + (delta < 0 ? -maxDelta.Raw : maxDelta.Raw));
        }

        public static Fixed32 Sqrt(in Fixed32 value)
        {
            if (value.Raw < 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (value.Raw == 0) return Fixed32.Zero;

            ulong n = (ulong)(uint)value.Raw << Fixed64.FractionalBits;

            int bits = 128 - (int)ulong.LeadingZeroCount(n);
            ulong x = 1UL << ((bits + 1) >> 1);

            while (true)
            {
                ulong y = (x + n / x) >> 1;
                if (y >= x) break;
                x = y;
            }

            while (x * x > n) x--;

            return new((int)x);
        }

        #endregion

        #region Fixed64

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Abs(in Fixed64 value) => value.Raw < 0 ? -value : value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Min(in Fixed64 left, in Fixed64 right) => left.Raw < right.Raw ? left : right;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Max(in Fixed64 left, in Fixed64 right) => left.Raw > right.Raw ? left : right;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Clamp(in Fixed64 value, in Fixed64 min, in Fixed64 max)
        {
            if (min.Raw > max.Raw) throw new ArgumentException("min must be less than or equal to max.");

            return value.Raw < min.Raw ? min : value.Raw > max.Raw ? max : value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Sign(in Fixed64 value) => Math.Sign(value.Raw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Floor(in Fixed64 value)
        {
            long raw = value.Raw;
            long remainder = raw & (Fixed64.OneRaw - 1);
            if (remainder == 0) return value;

            long integer = raw & unchecked((long)Fixed64.IntegerPartMask);
            return new(integer);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Ceiling(in Fixed64 value)
        {
            long raw = value.Raw;
            long remainder = raw & (Fixed64.OneRaw - 1);
            if (remainder == 0) return value;

            long integer = raw & unchecked((long)Fixed64.IntegerPartMask);

            Int128 candidate = (Int128)integer + Fixed64.OneRaw;
            if (candidate > long.MaxValue) return Fixed64.MaxValue;
            return new((long)candidate);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Truncate(in Fixed64 value) => new(value.Raw / Fixed64.OneRaw * Fixed64.OneRaw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Fraction(in Fixed64 value) => new(value.Raw % Fixed64.OneRaw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Round(in Fixed64 value)
        {
            long raw = value.Raw;

            long integer = raw / Fixed64.OneRaw;
            long fraction = Math.Abs(raw % Fixed64.OneRaw);

            if (fraction >= Fixed64.HalfRaw) integer += raw < 0 ? -1 : 1;

            return Fixed64.FromInt64(integer);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 Lerp(in Fixed64 a, in Fixed64 b, in Fixed64 t)
        {
            Int128 delta = (Int128)b.Raw - a.Raw;

            return new(unchecked(a.Raw + (long)((delta * t.Raw) >> Fixed64.FractionalBits)));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Fixed64 MoveTowards(in Fixed64 current, in Fixed64 target, in Fixed64 maxDelta)
        {
            if (maxDelta.Raw < 0) throw new ArgumentOutOfRangeException(nameof(maxDelta));

            Int128 delta = target.Raw - current.Raw;

            if (Int128.Abs(delta) <= maxDelta.Raw) return target;

            return new(current.Raw + (delta < 0 ? -maxDelta.Raw : maxDelta.Raw));
        }

        public static Fixed64 Sqrt(in Fixed64 value)
        {
            if (value.Raw < 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (value.Raw == 0) return Fixed64.Zero;

            UInt128 n = (UInt128)(ulong)value.Raw << Fixed64.FractionalBits;

            int bits = 128 - (int)UInt128.LeadingZeroCount(n);
            UInt128 x = (UInt128)1 << ((bits + 1) / 2);

            while (true)
            {
                UInt128 y = (x + n / x) >> 1;
                if (y >= x) break;
                x = y;
            }

            while (x * x > n) x--;

            return new((long)x);
        }

        #endregion
    }
}
