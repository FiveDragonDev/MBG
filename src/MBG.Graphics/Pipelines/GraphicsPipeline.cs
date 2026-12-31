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
        public BlendState BlendState { get; }
        public DepthState DepthState { get; }

        private readonly IShaderProgramBackend _shader;

        internal GraphicsPipeline(GraphicsDevice device, VertexLayout layout, ShaderProgram shader,
            IGraphicsPipelineBackend backend, BlendState blendState, DepthState depthState) : base(device, backend, shader.Lifetime)
        {
            Backend = backend;
            VertexLayout = layout;
            _shader = shader._backend;
            BlendState = blendState;
            DepthState = depthState;
        }
        public void SetTextureSlot(string name, int slot)
        {
            EnsureAvailable();
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentOutOfRangeException.ThrowIfNegative(slot);
            _shader.SetTextureSlot(name, slot);
        }
    }
}
