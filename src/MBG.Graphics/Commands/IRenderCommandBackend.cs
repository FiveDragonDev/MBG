using MBG.Graphics.Devices;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Textures;

namespace MBG.Graphics.Commands
{
    public interface IRenderCommandBackend
    {
        /// <summary>Activates native execution and begins a frame with all texture slots unbound.
        /// Commands through EndFrame execute synchronously without intervening application callbacks.</summary>
        void BeginFrame(int width, int height);
        void EndFrame();

        void Clear(float red, float green, float blue, float alpha);
        void SetViewport(int x, int y, int width, int height);
        void SetTexture(int slot, ITexture2DBackend? texture);
        void SetSampler(int slot, ISamplerBackend? sampler);

        void UpdateBuffer(IBufferBackend buffer, ReadOnlySpan<byte> data, int byteOffset) => buffer.Update(data, byteOffset);
        void UpdateTexture(ITexture2DBackend texture, ReadOnlySpan<byte> data, int x, int y, int width, int height) => texture.Update(data, x, y, width, height);

        void DrawIndexed(IGraphicsPipelineBackend pipeline, IBufferBackend vertices, IBufferBackend indices,
            int indexCount, int indexOffset, IndexFormat indexFormat);
    }
}
