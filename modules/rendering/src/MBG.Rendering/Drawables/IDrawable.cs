using MBG.Graphics;

namespace MBG.Rendering.Drawables
{
    public interface IDrawable
    {
        void Write(ref GeometryWriter<Vertex2D> writer);
    }
}
