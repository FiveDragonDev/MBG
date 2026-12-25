using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;

namespace MBG.Core.Mathematics
{
    internal static class BatchHelpers
    {
        public static void Validate<T1, T2, T3>(ReadOnlySpan<T1> left, ReadOnlySpan<T2> right, Span<T3> destination)
            where T1 : unmanaged where T2 : unmanaged where T3 : unmanaged
        {
            if (left.Length != right.Length) throw new ArgumentException("Input lengths must match.", nameof(right));
            Validate(left, destination);
            Validate(right, destination);
        }

        public static void Validate<T1, T2>(ReadOnlySpan<T1> source, Span<T2> destination)
            where T1 : unmanaged where T2 : unmanaged
        {
            if (destination.Length < source.Length) throw new ArgumentException("Destination is too short.", nameof(destination));

            var sourceBytes = MemoryMarshal.AsBytes(source);
            var destinationBytes = MemoryMarshal.AsBytes(destination[..source.Length]);

            if (sourceBytes.Overlaps(destinationBytes, out int offset) &&
                (offset != 0 || Unsafe.SizeOf<T1>() != Unsafe.SizeOf<T2>()))
                throw new ArgumentException("Input/output overlap requires the same start and element size.", nameof(destination));
        }
    }
}
