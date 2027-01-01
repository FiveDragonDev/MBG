using MBG.Graphics.Resources.Vertices;
using System.Numerics;
using System.Runtime.InteropServices;

namespace MBG.Rendering
{
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct Vertex2D(Vector2 pos, Vector2 uv)
    {
        public static readonly VertexLayout Layout = VertexLayout.For<Vertex2D>(0,
            new(0, (int)Marshal.OffsetOf<Vertex2D>(nameof(Position)), VertexFormat.F32x2),
            new(1, (int)Marshal.OffsetOf<Vertex2D>(nameof(UV)), VertexFormat.F32x2));

        public readonly Vector2 Position = pos;
        public readonly Vector2 UV = uv;
    }
}
