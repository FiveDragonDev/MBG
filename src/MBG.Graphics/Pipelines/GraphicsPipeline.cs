using MBG.Graphics.Devices;
using MBG.Graphics.Resources.Vertices;

namespace MBG.Graphics.Pipelines
{
    public sealed class GraphicsPipeline
    {
        public GraphicsDevice Device { get; }

        public VertexLayout? VertexLayout { get; init; }

        public GraphicsPipeline(GraphicsDevice device) => Device = device;
    }
}
