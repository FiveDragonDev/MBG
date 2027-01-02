using MBG.Graphics.Devices;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Rendering;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Textures;

namespace MBG.Graphics.Commands
{
    public interface IRenderCommandBackend
    {
        void BeginRenderPass(RenderPassDescription description, ITexture2DBackend? color, ITexture2DBackend? depth, int width, int height);
        void EndRenderPass();

        void AbortSubmission() { }

        void Clear(float red, float green, float blue, float alpha);
        void SetViewport(int x, int y, int width, int height);
        void SetUniform(int slot, IBufferBackend? buffer);
        void SetTexture(int slot, ITexture2DBackend? texture);
        void SetSampler(int slot, ISamplerBackend? sampler);

        void UpdateBuffer(IBufferBackend buffer, ReadOnlySpan<byte> data, int byteOffset) => buffer.Update(data, byteOffset);
        void UpdateTexture(ITexture2DBackend texture, ReadOnlySpan<byte> data, int x, int y, int width, int height) => texture.Update(data, x, y, width, height);

        void DrawIndexed(IGraphicsPipelineBackend pipeline, IBufferBackend vertices, IBufferBackend indices, int indexCount, int indexOffset, IndexFormat format);
        void DrawIndexedInstanced(IGraphicsPipelineBackend pipeline, IBufferBackend vertices, IBufferBackend indices, int indexCount, int instanceCount, int indexOffset, IndexFormat format);
    }
}
