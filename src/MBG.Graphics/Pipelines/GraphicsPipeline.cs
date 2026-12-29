using MBG.Graphics.Devices;
using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Resources.Vertices;
using MBG.Graphics.Resources;

namespace MBG.Graphics.Pipelines
{
    public sealed class GraphicsPipeline : GraphicsResource
    {
        internal readonly IGraphicsPipelineBackend Backend;

        public VertexLayout VertexLayout { get; }
        public ShaderProgram Shader { get; }
        public BlendState BlendState { get; }
        public DepthState DepthState { get; }

        private readonly bool _ownsShader;

        internal GraphicsPipeline(GraphicsDevice device, VertexLayout layout, ShaderProgram shader,
            IGraphicsPipelineBackend backend, BlendState blendState, DepthState depthState, bool ownsShader) : base(device)
        {
            Backend = backend;
            VertexLayout = layout;
            Shader = shader;
            BlendState = blendState;
            DepthState = depthState;
            _ownsShader = ownsShader;
        }
        protected override void DisposeCore()
        {
            Backend.Dispose();
            if (_ownsShader) Shader.Dispose();
        }
    }
}
