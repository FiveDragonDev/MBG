using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Normalized;
using System.Numerics;
using System.Runtime.InteropServices;

namespace MBG.Core.Mathematics.Vectors
{
    /// <summary>
    /// Allocation-free operations on contiguous vectors. Exact in-place operation is supported;
    /// shifted overlaps are rejected before writing. Destinations may be longer than the inputs.
    /// </summary>
    public static class Vec2Fix32Batch
    {
        /// <summary>Component-wise wrapping addition, with hardware acceleration when available.</summary>
        public static void Add(ReadOnlySpan<Vec2Fix32> left, ReadOnlySpan<Vec2Fix32> right, Span<Vec2Fix32> destination) =>
            AddSubtract(left, right, destination, subtract: false);

        /// <summary>Component-wise wrapping subtraction, with hardware acceleration when available.</summary>
        public static void Subtract(ReadOnlySpan<Vec2Fix32> left, ReadOnlySpan<Vec2Fix32> right, Span<Vec2Fix32> destination) =>
            AddSubtract(left, right, destination, subtract: true);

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
                    var av = new Vector<int>(a.Slice(i, width));
                    var bv = new Vector<int>(b.Slice(i, width));
                    (subtract ? av - bv : av + bv).CopyTo(result.Slice(i, width));
                }
            }
            for (; i < a.Length; i++)
                result[i] = subtract ? unchecked(a[i] - b[i]) : unchecked(a[i] + b[i]);
        }

        /// <summary>Scalar reference path, preserving fixed-point multiplication's wrapping and rounding.</summary>
        public static void Scale(ReadOnlySpan<Vec2Fix32> source, Fixed32 scale, Span<Vec2Fix32> destination)
        {
            Validate(source, destination);
            for (int i = 0; i < source.Length; i++) destination[i] = source[i] * scale;
        }

        public static void Lerp(ReadOnlySpan<Vec2Fix32> from, ReadOnlySpan<Vec2Fix32> to,
            Norm16 amount, Span<Vec2Fix32> destination)
        {
            Validate(from, to, destination);
            for (int i = 0; i < from.Length; i++) destination[i] = Vec2Fix32.Lerp(from[i], to[i], amount);
        }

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
