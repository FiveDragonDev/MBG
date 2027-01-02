using MBG.Core.Mathematics.Vectors;
using System.Runtime.InteropServices;

namespace MBG.Game.Base.Components
{
    [StructLayout(LayoutKind.Sequential, Size = Vec2Fix32.ByteSize)]
    public struct PreviousPosition
    {
        public Vec2Fix32 Value;

        public PreviousPosition(Vec2Fix32 value) => Value = value;
    }
}
