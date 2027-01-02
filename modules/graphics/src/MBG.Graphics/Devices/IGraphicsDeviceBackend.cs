using MBG.Graphics.Commands;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Resources.Textures;

namespace MBG.Graphics.Devices
{
    public enum IndexFormat { UInt16, UInt32 }
    public enum PresentMode { Immediate, VSync }

    public static class IndexFormatExtensions
    {
        public static int SizeInBytes(this IndexFormat format) => format switch
        {
            IndexFormat.UInt16 => sizeof(ushort),
            IndexFormat.UInt32 => sizeof(uint),

            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
    }

    public interface IGraphicsDeviceBackend : IDisposable
    {
        GraphicsDeviceInformation? Information => null;

        IRenderCommandBackend Commands { get; }

        IBufferBackend CreateBuffer(BufferUsage usage, int byteSize, ReadOnlySpan<byte> initialData, BufferUpdateHint updateHint);
        ITexture2DBackend CreateTexture2D(Texture2DDescription description, ReadOnlySpan<byte> data);
        ISamplerBackend CreateSampler(SamplerDescription description);
        IShaderProgramBackend CreateShaderProgram(ShaderCode vertex, ShaderCode fragment);
        IGraphicsPipelineBackend CreatePipeline(GraphicsPipelineDescription description, IShaderProgramBackend shader);

        void ValidateAccess();
        /// <summary>Takes ownership of release, including after partial execution. Invoke exactly once
        /// on the device thread when native work no longer needs frontend retention. An implementation
        /// that throws must still invoke or retain the callback. OpenGL can release immediately:
        /// GL deletion preserves objects needed by already issued commands.</summary>
        void RetireSubmission(Action release) => release();

        /// <summary>Drain native work and all retirement callbacks on the device thread, including
        /// failed/unfinished submissions. Called before shutdown releases resource owners.</summary>
        void WaitIdle() { }
        bool SupportsShaderFormat(ShaderCodeFormat format);
    }
}
