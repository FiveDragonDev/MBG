using MBG.Graphics.Devices;
using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Resources.Vertices;

namespace MBG.Graphics.Pipelines
{
    /// <summary>Immutable creation data. A referenced shader wrapper is borrowed, not retained;
    /// it must remain available until creation. Descriptions own no native resources.</summary>
    public sealed class GraphicsPipelineDescription
    {
        public VertexLayout VertexLayout { get; }
        public ShaderProgram? Shader { get; }
        public ShaderCode? VertexShader { get; }
        public ShaderCode? FragmentShader { get; }
        public PipelineLayout BindingLayout { get; }
        public BlendState BlendState { get; }
        public DepthState DepthState { get; }
        public RasterizerState RasterizerState { get; }
        public PrimitiveTopology Topology { get; }

        public GraphicsPipelineDescription(VertexLayout vertices, ShaderCode vertex, ShaderCode fragment,
            PipelineLayout? bindings = null, BlendState? blend = null, DepthState? depth = null,
            RasterizerState? rasterizer = null, PrimitiveTopology topology = PrimitiveTopology.Triangles)
            : this(vertices, null, vertex, fragment, bindings ?? PipelineLayout.Empty, blend ?? BlendState.Opaque,
                depth ?? DepthState.Disabled, rasterizer ?? RasterizerState.CullNone, topology)
        { }

        public GraphicsPipelineDescription(VertexLayout vertices, ShaderProgram shader,
            PipelineLayout? bindings = null, BlendState? blend = null, DepthState? depth = null,
            RasterizerState? rasterizer = null, PrimitiveTopology topology = PrimitiveTopology.Triangles)
            : this(vertices, shader, null, null, bindings ?? PipelineLayout.Empty, blend ?? BlendState.Opaque,
                depth ?? DepthState.Disabled, rasterizer ?? RasterizerState.CullNone, topology)
        { }

        internal GraphicsPipelineDescription(VertexLayout vertices, ShaderProgram? shader, ShaderCode? vertex, ShaderCode? fragment,
            PipelineLayout bindings, BlendState blend, DepthState depth, RasterizerState rasterizer, PrimitiveTopology topology)
        {
            ArgumentNullException.ThrowIfNull(vertices);
            if (shader is null && (vertex is null || fragment is null)) throw new InvalidOperationException("Both shader stages are required.");

            VertexLayout = vertices;
            Shader = shader;
            VertexShader = vertex;
            FragmentShader = fragment;
            BindingLayout = bindings;
            BlendState = blend;
            DepthState = depth;
            RasterizerState = rasterizer;
            Topology = topology;

            blend.Validate();
            depth.Validate();
            rasterizer.Validate();
            
            if (!Enum.IsDefined(topology)) throw new ArgumentOutOfRangeException(nameof(topology));
        }

        internal void Validate(GraphicsDeviceInformation? info)
        {
            if (VertexLayout.InstanceDivisor != 0) throw new NotSupportedException("Only per-vertex layouts are supported.");
            if (info is null) return;
            BindingLayout.ValidateSlots(info.MaxTextureSlots);
            foreach (var attribute in VertexLayout.Attributes)
                if (attribute.Location >= info.MaxVertexAttributes) throw new ArgumentException("Vertex location exceeds the device limit.");
            var required = Topology == PrimitiveTopology.Triangles ? GraphicsFeatures.IndexedTriangles : GraphicsFeatures.AdditionalTopologies;
            if (BlendState.Enabled) required |= GraphicsFeatures.AlphaBlend;
            if (DepthState.TestEnabled) required |= GraphicsFeatures.DepthTest;
            if (BindingLayout.Textures.Count != 0) required |= GraphicsFeatures.Textures2D;
            if ((info.ImplementedFeatures & required) != required) throw new NotSupportedException("Pipeline requires unsupported device features.");
        }
    }
}
