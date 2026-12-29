using MBG.Graphics.Devices;
using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Resources.Vertices;

namespace MBG.Graphics.Pipelines
{
    public sealed class GraphicsPipelineDescriptor
    {
        internal GraphicsDevice Device { get; }

        internal VertexLayout? VertexLayout { get; private set; }
        internal ShaderProgram? Shader { get; private set; }

        private ShaderCode? _vertexShader, _fragmentShader;
        
        private BlendState _blendState;
        private DepthState _depthState;

        public GraphicsPipelineDescriptor WithVertexShader(ShaderCode shader)
        {
            ArgumentNullException.ThrowIfNull(shader);

            Shader = null;
            _vertexShader = shader;
            return this;
        }

        public GraphicsPipelineDescriptor WithFragmentShader(ShaderCode shader)
        {
            ArgumentNullException.ThrowIfNull(shader);

            Shader = null;
            _fragmentShader = shader;
            return this;
        }

        public GraphicsPipelineDescriptor WithBlendState(BlendState state)
        {
            if (!Enum.IsDefined(state)) throw new ArgumentOutOfRangeException(nameof(state));

            _blendState = state;
            return this;
        }

        public GraphicsPipelineDescriptor WithDepthState(DepthState state)
        {
            if (!Enum.IsDefined(state)) throw new ArgumentOutOfRangeException(nameof(state));

            _depthState = state;
            return this;
        }

        internal GraphicsPipelineDescriptor(GraphicsDevice device) => Device = device;

        public GraphicsPipelineDescriptor WithLayout(VertexLayout layout)
        {
            ArgumentNullException.ThrowIfNull(layout);

            VertexLayout = layout;
            return this;
        }
        public GraphicsPipelineDescriptor WithShader(ShaderProgram shader)
        {
            ArgumentNullException.ThrowIfNull(shader);
            if (shader.Device != Device) throw new ArgumentException("Shader belongs to another device.", nameof(shader));

            shader.EnsureAvailable();
            
            Shader = shader;
            _vertexShader = _fragmentShader = null;
            return this;
        }

        public GraphicsPipeline Build()
        {
            Device.EnsureAvailable();
            if (VertexLayout is null || (Shader is null && (_vertexShader is null || _fragmentShader is null)))
                throw new InvalidOperationException("A pipeline requires a vertex layout and a shader program.");

            bool ownsShader = Shader is null;
            var shader = Shader ?? Device.CreateShaderProgram(_vertexShader!, _fragmentShader!);
            
            try
            {
                shader.EnsureAvailable();
                return new(Device, VertexLayout, shader,
                    Device._backend.CreatePipeline(VertexLayout, shader._backend, _blendState, _depthState),
                    _blendState, _depthState, ownsShader);
            }
            catch
            {
                if (ownsShader) shader.Dispose();
                throw;
            }
        }
    }
}
