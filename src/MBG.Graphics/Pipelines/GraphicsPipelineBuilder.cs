using MBG.Graphics.Devices;
using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Resources.Vertices;

namespace MBG.Graphics.Pipelines
{
    public sealed class GraphicsPipelineBuilder
    {
        private readonly GraphicsDevice _device;
        private VertexLayout? _vertices;
        private ShaderProgram? _shader;
        private ShaderCode? _vertex, _fragment;
        private PipelineLayout _bindings = PipelineLayout.Empty;
        private BlendState _blend = BlendState.Opaque;
        private DepthState _depth = DepthState.Disabled;
        private RasterizerState _rasterizer = RasterizerState.CullNone;
        private PrimitiveTopology _topology = PrimitiveTopology.Triangles;

        internal GraphicsPipelineBuilder(GraphicsDevice device) => _device = device;
        public GraphicsPipelineBuilder WithLayout(VertexLayout layout)
        {
            ArgumentNullException.ThrowIfNull(layout);
            _vertices = layout;
            return this;
        }
        public GraphicsPipelineBuilder WithBindingLayout(PipelineLayout layout)
        {
            ArgumentNullException.ThrowIfNull(layout);
            _bindings = layout;
            return this;
        }
        public GraphicsPipelineBuilder WithVertexShader(ShaderCode shader)
        {
            ArgumentNullException.ThrowIfNull(shader);
            _shader = null;
            _vertex = shader;
            return this;
        }
        public GraphicsPipelineBuilder WithFragmentShader(ShaderCode shader)
        {
            ArgumentNullException.ThrowIfNull(shader);
            _shader = null;
            _fragment = shader;
            return this;
        }
        public GraphicsPipelineBuilder WithShaders(ShaderCode vertex, ShaderCode fragment) => WithVertexShader(vertex).WithFragmentShader(fragment);
        public GraphicsPipelineBuilder WithShader(ShaderProgram shader)
        {
            ArgumentNullException.ThrowIfNull(shader);
            if (shader.Device != _device) throw new ArgumentException("Shader belongs to another device.", nameof(shader));
            shader.EnsureAvailable();
            _shader = shader;
            _vertex = _fragment = null;
            return this;
        }
        public GraphicsPipelineBuilder WithBlendState(BlendState state)
        {
            ArgumentNullException.ThrowIfNull(state);
            _blend = state;
            return this;
        }
        public GraphicsPipelineBuilder WithDepthState(DepthState state)
        {
            ArgumentNullException.ThrowIfNull(state);
            _depth = state;
            return this;
        }
        public GraphicsPipelineBuilder WithRasterizerState(RasterizerState state)
        {
            ArgumentNullException.ThrowIfNull(state);
            _rasterizer = state;
            return this;
        }
        public GraphicsPipelineBuilder WithTopology(PrimitiveTopology topology)
        {
            _topology = topology;
            return this;
        }

        public GraphicsPipelineDescription ToDescription() => new(_vertices ?? throw new InvalidOperationException("A vertex layout is required."),
            _shader, _vertex, _fragment, _bindings, _blend, _depth, _rasterizer, _topology);
        public GraphicsPipeline Build() => _device.CreateGraphicsPipeline(ToDescription());
    }
}
