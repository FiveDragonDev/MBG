using MBG.Graphics.Pipelines;
using MBG.Graphics.Commands;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Resources.Vertices;
using MBG.Graphics.Resources.Textures;

namespace MBG.Graphics.Devices
{
    public enum IndexFormat { UInt16, UInt32 }
    public enum PresentMode { Immediate, VSync }

    public interface IGraphicsDeviceBackend : IDisposable
    {
        GraphicsDeviceInformation? Information => null;

        IRenderCommandBackend Commands { get; }
        
        IBufferBackend CreateBuffer<T>(BufferUsage usage, ReadOnlySpan<T> data) where T : unmanaged;
        ITexture2DBackend CreateTexture2D(int width, int height, TextureFormat format, ReadOnlySpan<byte> data,
            TextureFilter filter, TextureAddressMode addressMode);
        IShaderProgramBackend CreateShaderProgram(ShaderCode vertex, ShaderCode fragment);
        IGraphicsPipelineBackend CreatePipeline(VertexLayout layout, IShaderProgramBackend shader,
            BlendState blendState, DepthState depthState);

        void Present(PresentMode mode);

        void ValidateAccess();
        bool SupportsShaderFormat(ShaderCodeFormat format);
    }
}
