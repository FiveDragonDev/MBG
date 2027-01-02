using MBG.Graphics;
using System.Numerics;

namespace MBG.Rendering.Drawables
{
    public struct Rectangle : IDrawable
    {
        public readonly Matrix4x4 TransformMatrix =>
            Matrix4x4.CreateScale(new Vector3(Size, 1)) *
            Matrix4x4.CreateRotationZ(Angle) *
            Matrix4x4.CreateTranslation(new Vector3(Position, 0));

        public Vector2 Position, Size;
        public float Angle;

        public Rectangle(Vector2 position, Vector2 size)
        {
            Position = position;
            Size = size;
        }

        public readonly void Write(ref GeometryWriter<Vertex2D> writer)
        {
            int a = writer.AddVertex(new Vertex2D(new(-0.5f, -0.5f), new Vector2(0, 0)));
            int b = writer.AddVertex(new Vertex2D(new(0.5f, -0.5f), new Vector2(1, 0)));
            int c = writer.AddVertex(new Vertex2D(new(0.5f, 0.5f), new Vector2(1, 1)));
            int d = writer.AddVertex(new Vertex2D(new(-0.5f, 0.5f), new Vector2(0, 1)));

            writer.AddTriangle(a, b, c);
            writer.AddTriangle(a, c, d);
        }
    }
}
