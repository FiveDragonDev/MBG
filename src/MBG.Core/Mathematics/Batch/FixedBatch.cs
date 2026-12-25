using System.Numerics;
using System.Runtime.InteropServices;

namespace MBG.Core.Mathematics.FixedPoint
{
    public static class FixedBatch
    {
        /// <summary>Scales Q16.16 values with the same wrapping and rounding as Fixed32 multiplication.</summary>
        public static void Scale(ReadOnlySpan<Fixed32> source, Fixed32 scale, Span<Fixed32> destination)
        {
            BatchHelpers.Validate(source, destination);
            Fixed32BatchKernel.Scale(MemoryMarshal.Cast<Fixed32, int>(source), scale.Raw,
                MemoryMarshal.Cast<Fixed32, int>(destination[..source.Length]));
        }

        /// <summary>Computes left + right * scale, supporting either input as the destination.</summary>
        public static void AddScaled(ReadOnlySpan<Fixed32> left, ReadOnlySpan<Fixed32> right,
            Fixed32 scale, Span<Fixed32> destination)
        {
            BatchHelpers.Validate(left, right, destination);
            Fixed32BatchKernel.AddScaled(MemoryMarshal.Cast<Fixed32, int>(left),
                MemoryMarshal.Cast<Fixed32, int>(right), scale.Raw,
                MemoryMarshal.Cast<Fixed32, int>(destination[..left.Length]));
        }

        public static void Add(ReadOnlySpan<Fixed32> left, ReadOnlySpan<Fixed32> right, Span<Fixed32> destination) =>
            AddSubtract32(left, right, destination, false);

        public static void Subtract(ReadOnlySpan<Fixed32> left, ReadOnlySpan<Fixed32> right, Span<Fixed32> destination) =>
            AddSubtract32(left, right, destination, true);

        public static void Add(ReadOnlySpan<Fixed64> left, ReadOnlySpan<Fixed64> right, Span<Fixed64> destination) =>
            AddSubtract64(left, right, destination, false);

        public static void Subtract(ReadOnlySpan<Fixed64> left, ReadOnlySpan<Fixed64> right, Span<Fixed64> destination) =>
            AddSubtract64(left, right, destination, true);

        internal static void AddSubtract32(ReadOnlySpan<Fixed32> left, ReadOnlySpan<Fixed32> right,
            Span<Fixed32> destination, bool subtract)
        {
            BatchHelpers.Validate(left, right, destination);

            var a = MemoryMarshal.Cast<Fixed32, int>(left);
            var b = MemoryMarshal.Cast<Fixed32, int>(right);
            var result = MemoryMarshal.Cast<Fixed32, int>(destination[..left.Length]);

            int i = 0;
            if (Vector.IsHardwareAccelerated)
            {
                int width = Vector<int>.Count;
                if (subtract)
                {
                    for (; i <= a.Length - width; i += width)
                    {
                        Vector<int> av = new(a.Slice(i, width));
                        Vector<int> bv = new(b.Slice(i, width));
                        (av - bv).CopyTo(result.Slice(i, width));
                    }
                }
                else
                {
                    for (; i <= a.Length - width; i += width)
                    {
                        Vector<int> av = new(a.Slice(i, width));
                        Vector<int> bv = new(b.Slice(i, width));
                        (av + bv).CopyTo(result.Slice(i, width));
                    }
                }
            }
            for (; i < a.Length; i++) result[i] = subtract ? unchecked(a[i] - b[i]) : unchecked(a[i] + b[i]);
        }

        internal static void AddSubtract64(ReadOnlySpan<Fixed64> left, ReadOnlySpan<Fixed64> right,
            Span<Fixed64> destination, bool subtract)
        {
            BatchHelpers.Validate(left, right, destination);

            var a = MemoryMarshal.Cast<Fixed64, long>(left);
            var b = MemoryMarshal.Cast<Fixed64, long>(right);
            var result = MemoryMarshal.Cast<Fixed64, long>(destination[..left.Length]);

            int i = 0;
            if (Vector.IsHardwareAccelerated)
            {
                int width = Vector<long>.Count;
                if (subtract)
                {
                    for (; i <= a.Length - width; i += width)
                    {
                        Vector<long> av = new(a.Slice(i, width));
                        Vector<long> bv = new(b.Slice(i, width));
                        (av - bv).CopyTo(result.Slice(i, width));
                    }
                }
                else
                {
                    for (; i <= a.Length - width; i += width)
                    {
                        Vector<long> av = new(a.Slice(i, width));
                        Vector<long> bv = new(b.Slice(i, width));
                        (av + bv).CopyTo(result.Slice(i, width));
                    }
                }
            }
            for (; i < a.Length; i++) result[i] = subtract ? unchecked(a[i] - b[i]) : unchecked(a[i] + b[i]);
        }
    }
}
