using MBG.Core.Geometry;
using MBG.Core.Mathematics.Vectors;
using System.Runtime.InteropServices;

namespace MBG.Game.Physics.Components.Colliders
{
    /// <summary>An axis-aligned box in local coordinates relative to Position.</summary>
    [StructLayout(LayoutKind.Sequential, Size = AABB2.ByteSize)]
    public struct BoxCollider
    {
        public AABB2 Box;

        public BoxCollider(AABB2 box) => Box = box;

        public readonly AABB2 ToWorld(Vec2Fix32 position) => Box.IsEmpty ? AABB2.Empty : Box.Translate(position);
    }
}
