using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Normalized;
using System.Numerics;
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
            BatchHelpers.Validate(source, destination);

            var src = MemoryMarshal.Cast<Vec2Fix32, int>(source);
            var dst = MemoryMarshal.Cast<Vec2Fix32, int>(destination[..source.Length]);

            Fixed32BatchKernel.Scale(src, scale.Raw, dst);
        }

        /// <summary>
        /// destination = left + right * scale (component-wise).
        /// Поддерживает in-place destination == left (типичный случай) и destination == right.
        /// </summary>
        public static void AddScaled(ReadOnlySpan<Vec2Fix32> left, ReadOnlySpan<Vec2Fix32> right,
            Fixed32 scale, Span<Vec2Fix32> destination)
        {
            BatchHelpers.Validate(left, right, destination);

            var l = MemoryMarshal.Cast<Vec2Fix32, int>(left);
            var r = MemoryMarshal.Cast<Vec2Fix32, int>(right);
            var d = MemoryMarshal.Cast<Vec2Fix32, int>(destination[..left.Length]);
            Fixed32BatchKernel.AddScaled(l, r, scale.Raw, d);
        }

        public static void Lerp(ReadOnlySpan<Vec2Fix32> from, ReadOnlySpan<Vec2Fix32> to,
            Norm16 amount, Span<Vec2Fix32> destination)
        {
            BatchHelpers.Validate(from, to, destination);
            for (int i = 0; i < from.Length; i++) destination[i] = Vec2Fix32.Lerp(from[i], to[i], amount);
        }

        /// <summary>Computes exact Length64 values, with AVX2 squared lengths and integer square roots.</summary>
        public static void GetLengths64(ReadOnlySpan<Vec2Fix32> source, Span<Fixed64> destination)
        {
            BatchHelpers.Validate(source, destination);
            int i = 0;
            if (Avx2.IsSupported)
            {
                var raw = MemoryMarshal.Cast<Vec2Fix32, int>(source);
                for (; i <= source.Length - 4; i += 4)
                {
                    var xy = Vector256.Create(raw.Slice(i * 2, 8));
                    var y = Avx2.ShiftRightLogical(xy.AsUInt64(), 32).AsInt32();
                    // The sum can be 2^63, so keep it unsigned until the wide square root.
                    var squared = Avx2.Add(Avx2.Multiply(xy, xy).AsUInt64(), Avx2.Multiply(y, y).AsUInt64());
                    for (int lane = 0; lane < 4; lane++)
                        destination[i + lane] = Fixed64.FromRaw((long)FixedMath.SqrtRaw((UInt128)squared.GetElement(lane) << 32));
                }
            }
            for (; i < source.Length; i++) destination[i] = source[i].Length64;
        }

        /// <summary>Computes pairwise distances with wide differences, matching Vec2Fix32.Distance.</summary>
        public static void GetDistances64(ReadOnlySpan<Vec2Fix32> left, ReadOnlySpan<Vec2Fix32> right, Span<Fixed64> destination)
        {
            BatchHelpers.Validate(left, right, destination);
            for (int i = 0; i < left.Length; i++) destination[i] = Vec2Fix32.Distance(left[i], right[i]);
        }

        private static void AddSubtract(ReadOnlySpan<Vec2Fix32> left, Vec2Fix32 right,
            Span<Vec2Fix32> destination, bool subtract)
        {
            BatchHelpers.Validate(left, destination);

            var a = MemoryMarshal.Cast<Vec2Fix32, int>(left);
            var result = MemoryMarshal.Cast<Vec2Fix32, int>(destination[..left.Length]);

            int rx = right.X.Raw;
            int ry = right.Y.Raw;
            int i = 0;

            if (Vector.IsHardwareAccelerated)
            {
                int width = Vector<int>.Count;
                Span<int> pattern = stackalloc int[width];
                for (int k = 0; k < width; k += 2)
                {
                    pattern[k] = rx;
                    pattern[k + 1] = ry;
                }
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
            BatchHelpers.Validate(left, right, destination);
            var a = MemoryMarshal.Cast<Vec2Fix32, Fixed32>(left);
            var b = MemoryMarshal.Cast<Vec2Fix32, Fixed32>(right);
            var result = MemoryMarshal.Cast<Vec2Fix32, Fixed32>(destination[..left.Length]);
            FixedBatch.AddSubtract32(a, b, result, subtract);
        }

    }
}
