using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Normalized;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace MBG.Core.Mathematics.Vectors
{
    public static class Vec2Fix32Batch
    {
        public static void Add(ReadOnlySpan<Vec2Fix32> left, Vec2Fix32 right, Span<Vec2Fix32> destination) =>
            AddSubtract(left, right, destination, subtract: false);

        public static void Subtract(ReadOnlySpan<Vec2Fix32> left, Vec2Fix32 right, Span<Vec2Fix32> destination) =>
            AddSubtract(left, right, destination, subtract: true);

        public static void Add(ReadOnlySpan<Vec2Fix32> left, ReadOnlySpan<Vec2Fix32> right, Span<Vec2Fix32> destination) =>
            AddSubtract(left, right, destination, subtract: false);

        public static void Subtract(ReadOnlySpan<Vec2Fix32> left, ReadOnlySpan<Vec2Fix32> right, Span<Vec2Fix32> destination) =>
            AddSubtract(left, right, destination, subtract: true);

        /// <summary>
        /// destination = source * scale (component-wise).
        /// Semantics: unchecked((int)(((long)raw * scale.Raw) >> FractionalBits)), matching Fixed32.
        /// AVX2 fast path; scalar tail.
        /// </summary>
        public static void Scale(ReadOnlySpan<Vec2Fix32> source, Fixed32 scale, Span<Vec2Fix32> destination)
        {
            Validate(source, destination);

            var src =  MemoryMarshal.Cast<Vec2Fix32, int>(source);
            var dst = MemoryMarshal.Cast<Vec2Fix32, int>(destination[..source.Length]);

            ref var srcRef = ref MemoryMarshal.GetReference(src);
            
            int n = src.Length;
            int i = 0;
            int sraw = scale.Raw;

            if (Avx2.IsSupported)
            {
                Vector256<int> s = Vector256.Create(sraw);

                for (; i + 8 <= n; i += 8)
                {
                    Vector256<int> rv = Load256(ref Unsafe.Add(ref srcRef, i));

                    Vector256<long> prodX = Avx2.Multiply(rv, s);
                    Vector256<int> rvOdd = Avx2.ShiftRightLogical(rv.AsUInt64(), 32).AsInt32();
                    Vector256<long> prodY = Avx2.Multiply(rvOdd, s);

                    Vector256<long> resX = Avx2.ShiftRightLogical(
                        prodX.AsUInt64(), Fixed32.FractionalBits).AsInt64();
                    Vector256<long> resY = Avx2.ShiftRightLogical(
                        prodY.AsUInt64(), Fixed32.FractionalBits).AsInt64();

                    Vector256<int> xs = Avx2.Shuffle(resX.AsInt32(), 0x88);
                    Vector256<int> ys = Avx2.Shuffle(resY.AsInt32(), 0x88);

                    Vector256<int> result = Avx2.UnpackLow(xs, ys);

                    Store256(ref dst[i], result);
                }
            }

            for (; i < n; i++)
                dst[i] = unchecked((int)(((long)src[i] * sraw) >> Fixed32.FractionalBits));
        }

        /// <summary>
        /// destination = left + right * scale (component-wise).
        /// Поддерживает in-place destination == left (типичный случай) и destination == right.
        /// </summary>
        public static void AddScaled(ReadOnlySpan<Vec2Fix32> left, ReadOnlySpan<Vec2Fix32> right,
            Fixed32 scale, Span<Vec2Fix32> destination)
        {
            if (left.Length != right.Length)
                throw new ArgumentException("Input lengths must match.", nameof(right));
            Validate(left, destination);
            Validate(right, destination);

            var l = MemoryMarshal.Cast<Vec2Fix32, int>(left);
            var r = MemoryMarshal.Cast<Vec2Fix32, int>(right);
            ref var lRef = ref MemoryMarshal.GetReference(l);
            ref var rRef = ref MemoryMarshal.GetReference(r);

            var d = MemoryMarshal.Cast<Vec2Fix32, int>(destination[..left.Length]);
            int n = l.Length;
            int i = 0;
            int sraw = scale.Raw;

            if (Avx2.IsSupported)
            {
                Vector256<int> s = Vector256.Create(sraw);

                for (; i + 8 <= n; i += 8)
                {
                    Vector256<int> rv = Load256(ref Unsafe.Add(ref rRef, i));
                    Vector256<int> lv = Load256(ref Unsafe.Add(ref lRef, i));

                    Vector256<long> prodX = Avx2.Multiply(rv, s);
                    Vector256<int> rvOdd = Avx2.ShiftRightLogical(rv.AsUInt64(), 32).AsInt32();
                    Vector256<long> prodY = Avx2.Multiply(rvOdd, s);

                    Vector256<long> resX = Avx2.ShiftRightLogical(
                        prodX.AsUInt64(), Fixed32.FractionalBits).AsInt64();
                    Vector256<long> resY = Avx2.ShiftRightLogical(
                        prodY.AsUInt64(), Fixed32.FractionalBits).AsInt64();

                    Vector256<int> xs = Avx2.Shuffle(resX.AsInt32(), 0x88);
                    Vector256<int> ys = Avx2.Shuffle(resY.AsInt32(), 0x88);
                    Vector256<int> scaled = Avx2.UnpackLow(xs, ys);

                    Store256(ref d[i], Avx2.Add(lv, scaled));
                }
            }

            for (; i < n; i++)
            {
                int prod = unchecked((int)(((long)r[i] * sraw) >> Fixed32.FractionalBits));
                d[i] = unchecked(l[i] + prod);
            }
        }

        public static void Lerp(ReadOnlySpan<Vec2Fix32> from, ReadOnlySpan<Vec2Fix32> to,
            Norm16 amount, Span<Vec2Fix32> destination)
        {
            Validate(from, to, destination);
            for (int i = 0; i < from.Length; i++) destination[i] = Vec2Fix32.Lerp(from[i], to[i], amount);
        }

        private static void AddSubtract(ReadOnlySpan<Vec2Fix32> left, Vec2Fix32 right,
            Span<Vec2Fix32> destination, bool subtract)
        {
            Validate(left, destination);

            var a = MemoryMarshal.Cast<Vec2Fix32, int>(left);
            var result = MemoryMarshal.Cast<Vec2Fix32, int>(destination[..left.Length]);

            int rx = right.X.Raw;
            int ry = right.Y.Raw;
            int i = 0;

            if (Vector.IsHardwareAccelerated)
            {
                int width = Vector<int>.Count;
                Span<int> pattern = stackalloc int[width];
                for (int k = 0; k < width; k += 2) { pattern[k] = rx; pattern[k + 1] = ry; }
                Vector<int> bv = new(pattern);

                for (; i <= a.Length - width; i += width)
                {
                    Vector<int> av = new(a.Slice(i, width));
                    (subtract ? av - bv : av + bv).CopyTo(result.Slice(i, width));
                }
            }

            for (; i < a.Length; i += 2)
            {
                result[i] = subtract ? unchecked(a[i] - rx) : unchecked(a[i] + rx);
                result[i + 1] = subtract ? unchecked(a[i + 1] - ry) : unchecked(a[i + 1] + ry);
            }
        }

        private static void AddSubtract(ReadOnlySpan<Vec2Fix32> left, ReadOnlySpan<Vec2Fix32> right,
            Span<Vec2Fix32> destination, bool subtract)
        {
            Validate(left, right, destination);
            var a = MemoryMarshal.Cast<Vec2Fix32, int>(left);
            var b = MemoryMarshal.Cast<Vec2Fix32, int>(right);
            var result = MemoryMarshal.Cast<Vec2Fix32, int>(destination[..left.Length]);
            int i = 0;

            if (Vector.IsHardwareAccelerated)
            {
                int width = Vector<int>.Count;
                for (; i <= a.Length - width; i += width)
                {
                    Vector<int> av = new(a.Slice(i, width));
                    Vector<int> bv = new(b.Slice(i, width));
                    (subtract ? av - bv : av + bv).CopyTo(result.Slice(i, width));
                }
            }
            for (; i < a.Length; i++)
                result[i] = subtract ? unchecked(a[i] - b[i]) : unchecked(a[i] + b[i]);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector256<int> Load256(ref int src) =>
            Unsafe.ReadUnaligned<Vector256<int>>(ref Unsafe.As<int, byte>(ref src));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Store256(ref int dst, Vector256<int> value) =>
            Unsafe.WriteUnaligned(ref Unsafe.As<int, byte>(ref dst), value);

        private static void Validate(ReadOnlySpan<Vec2Fix32> left, ReadOnlySpan<Vec2Fix32> right, Span<Vec2Fix32> destination)
        {
            if (left.Length != right.Length) throw new ArgumentException("Input lengths must match.", nameof(right));
            Validate(left, destination);
            Validate(right, destination);
        }

        private static void Validate(ReadOnlySpan<Vec2Fix32> source, Span<Vec2Fix32> destination)
        {
            if (destination.Length < source.Length) throw new ArgumentException("Destination is too short.", nameof(destination));
            if (source.Overlaps(destination[..source.Length], out int offset) && offset != 0)
                throw new ArgumentException("Shifted input/output overlap is not supported.", nameof(destination));
        }
    }
}
