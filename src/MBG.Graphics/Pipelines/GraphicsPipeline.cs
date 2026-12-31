using MBG.Graphics.Devices;
using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Resources.Vertices;
using MBG.Graphics.Resources;

namespace MBG.Graphics.Pipelines
{
    public sealed class GraphicsPipeline : GraphicsResource
    {
        public VertexLayout VertexLayout => Description.VertexLayout;
        public PipelineLayout BindingLayout => Description.BindingLayout;
        public BlendState BlendState => Description.BlendState;
        public DepthState DepthState => Description.DepthState;
        public RasterizerState RasterizerState => Description.RasterizerState;
        public PrimitiveTopology Topology => Description.Topology;

        public GraphicsPipelineDescription Description { get; }

        internal readonly IGraphicsPipelineBackend Backend;

        internal GraphicsPipeline(GraphicsDevice device, GraphicsPipelineDescription description, ShaderProgram shader,
            IGraphicsPipelineBackend backend) : base(device, backend, shader.Lifetime)
        {
            Backend = backend;
            Description = description;
        }
    }
}
