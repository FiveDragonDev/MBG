using MBG.Graphics.Devices;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Textures;

namespace MBG.Graphics.Commands
{
    public interface IRenderCommandBackend
    {
        /// <summary>Begins a frame with all texture slots unbound.</summary>
        void BeginFrame(int width, int height);
        void EndFrame();

        void Clear(float red, float green, float blue, float alpha);
        void SetViewport(int x, int y, int width, int height);
        void SetTexture(int slot, ITexture2DBackend? texture);

        void DrawIndexed(IGraphicsPipelineBackend pipeline, IBufferBackend vertices, IBufferBackend indices,
            int indexCount, int indexOffset, IndexFormat indexFormat);
    }
}
