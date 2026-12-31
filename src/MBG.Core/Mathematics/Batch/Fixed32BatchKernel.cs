using MBG.Core.Mathematics.FixedPoint;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace MBG.Core.Mathematics.Batch
{
    // Callers validate lengths and overlap before entering these raw Q16.16 kernels.
    internal static class Fixed32BatchKernel
    {
        internal static void Scale(ReadOnlySpan<int> source, int scale, Span<int> destination)
        {
            int i = 0;
            if (Avx2.IsSupported)
            {
                var factor = Vector256.Create(scale);
                for (; i <= source.Length - 8; i += 8)
                    Multiply(Vector256.Create(source.Slice(i, 8)), factor).CopyTo(destination.Slice(i, 8));
            }
            for (; i < source.Length; i++)
                destination[i] = unchecked((int)(((long)source[i] * scale) >> Fixed32.FractionalBits));
        }

        internal static void AddScaled(ReadOnlySpan<int> left, ReadOnlySpan<int> right, int scale, Span<int> destination)
        {
            int i = 0;
            if (Avx2.IsSupported)
            {
                var factor = Vector256.Create(scale);
                for (; i <= left.Length - 8; i += 8)
                {
                    var a = Vector256.Create(left.Slice(i, 8));
                    var b = Vector256.Create(right.Slice(i, 8));
                    Avx2.Add(a, Multiply(b, factor)).CopyTo(destination.Slice(i, 8));
                }
            }
            for (; i < left.Length; i++)
                destination[i] = unchecked(left[i] + (int)(((long)right[i] * scale) >> Fixed32.FractionalBits));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector256<int> Multiply(Vector256<int> value, Vector256<int> factor)
        {
            var even = Avx2.Multiply(value, factor);
            var odd = Avx2.Multiply(Avx2.ShiftRightLogical(value.AsUInt64(), 32).AsInt32(), factor);
            // Only the low 32 bits after shifting survive narrowing. Logical and
            // arithmetic shifts therefore produce identical wrapped Q16.16 results.
            var x = Avx2.ShiftRightLogical(even.AsUInt64(), Fixed32.FractionalBits).AsInt32();
            var y = Avx2.ShiftRightLogical(odd.AsUInt64(), Fixed32.FractionalBits).AsInt32();
            return Avx2.UnpackLow(Avx2.Shuffle(x, 0x88), Avx2.Shuffle(y, 0x88));
        }
    }
}
