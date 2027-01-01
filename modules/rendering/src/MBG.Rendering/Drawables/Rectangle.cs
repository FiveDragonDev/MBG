using MBG.Graphics;
using System.Numerics;

namespace MBG.Rendering.Drawables
{
    public struct Rectangle : IDrawable
    {
        public Vector2 Position, Size;

        public Rectangle(Vector2 position, Vector2 size)
        {
            Position = position;
            Size = size;
        }

        public readonly void Write(ref GeometryWriter<Vertex2D> writer)
        {
            int a = writer.AddVertex(new Vertex2D(Position, new Vector2(0, 0)));
            int b = writer.AddVertex(new Vertex2D(Position + new Vector2(Size.X, 0), new Vector2(1, 0)));
            int c = writer.AddVertex(new Vertex2D(Position + Size, new Vector2(1, 1)));
            int d = writer.AddVertex(new Vertex2D(Position + new Vector2(0, Size.Y), new Vector2(0, 1)));

            writer.AddTriangle(a, b, c);
            writer.AddTriangle(a, c, d);
        }
    }
}
