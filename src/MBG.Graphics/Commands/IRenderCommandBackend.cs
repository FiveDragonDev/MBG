using MBG.Graphics.Devices;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Resources.Buffers;

namespace MBG.Graphics.Commands
{
    public interface IRenderCommandBackend
    {
        void BeginFrame(int width, int height);
        void EndFrame();

        void Clear(float red, float green, float blue, float alpha);
        void SetViewport(int x, int y, int width, int height);

        void DrawIndexed(IGraphicsPipelineBackend pipeline, IBufferBackend vertices, IBufferBackend indices,
            int indexCount, int indexOffset, IndexFormat indexFormat);
    }
}
