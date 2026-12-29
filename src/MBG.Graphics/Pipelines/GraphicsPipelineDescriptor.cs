using MBG.Graphics.Devices;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Vertices;

namespace MBG.Graphics.Pipelines
{
    public sealed class GraphicsPipelineDescriptor
    {
        internal GraphicsDevice Device { get; }

        internal VertexLayout? VertexLayout { get; private set; }

        internal GraphicsPipelineDescriptor(GraphicsDevice device) => Device = device;

        public GraphicsPipelineDescriptor WithLayout(VertexLayout layout)
        {
            VertexLayout = layout;
            return this;
        }

        public GraphicsPipeline Build() => new(Device)
        {
            VertexLayout = VertexLayout,
        };
    }
}
