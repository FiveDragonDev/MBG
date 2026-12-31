using MBG.Core.Mathematics.Vectors;
using System.Runtime.InteropServices;

namespace MBG.Game.Base.Components
{
    [StructLayout(LayoutKind.Sequential, Size = Vec2Fix32.ByteSize)]
    public struct Position
    {
        public Vec2Fix32 Value;

        public Position(Vec2Fix32 value) => Value = value;
    }
}
