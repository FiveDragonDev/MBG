using MBG.Core.Mathematics.Vectors;
using System.Runtime.CompilerServices;

namespace MBG.Core.Geometry
{
    internal static class GeometryMath
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static UInt128 SquareSumRaw(long x, long y) =>
            (UInt128)((Int128)x * x) + (UInt128)((Int128)y * y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static UInt128 DistanceSquaredRaw(Vec2Fix32 a, Vec2Fix32 b) =>
            SquareSumRaw((long)a.X.Raw - b.X.Raw, (long)a.Y.Raw - b.Y.Raw);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static Int128 CrossRaw(long ax, long ay, long bx, long by) =>
            (Int128)ax * by - (Int128)ay * bx;
    }
}
