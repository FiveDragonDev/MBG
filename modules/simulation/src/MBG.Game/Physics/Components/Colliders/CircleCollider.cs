using MBG.Core.Geometry;
using MBG.Core.Mathematics.Vectors;
using System.Runtime.InteropServices;

namespace MBG.Game.Physics.Components.Colliders
{
    /// <summary>A circle in local coordinates relative to Position. Non-positive radii are ignored.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct CircleCollider
    {
        public Circle Circle;

        public CircleCollider(Circle circle) => Circle = circle;

        public readonly Circle ToWorld(Vec2Fix32 position) => Circle.Translate(position);
    }
}
