using MBG.Core.Mathematics.Vectors;
using System.Runtime.InteropServices;

namespace MBG.Game.Physics.Components
{
    [StructLayout(LayoutKind.Sequential, Size = Vec2Fix32.ByteSize)]
    public struct Velocity
    {
        public Vec2Fix32 Value;

        public Velocity(Vec2Fix32 value) => Value = value;
    }
}
