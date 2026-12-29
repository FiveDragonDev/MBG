using MBG.Graphics.Pipelines;
using MBG.Graphics.Resources.Buffers;

namespace MBG.Graphics.Devices
{
    internal interface IGraphicsDeviceBackend : IDisposable
    {
        IBufferBackend CreateBuffer<T>(BufferUsage usage, ReadOnlySpan<T> data) where T : unmanaged;
    }

    public sealed class GraphicsDevice : IDisposable
    {
        internal readonly IGraphicsDeviceBackend _backend;

        internal GraphicsDevice(IGraphicsDeviceBackend backend)
        {
            ArgumentNullException.ThrowIfNull(backend);
            _backend = backend;
        }

        public Buffer<T> CreateBuffer<T>(BufferUsage usage, ReadOnlySpan<T> data) where T : unmanaged
        {
            var resource = _backend.CreateBuffer(usage, data);
            return new(this, resource);
        }

        public GraphicsPipelineDescriptor CreateGraphicsPipeline() => new(this);

        public void Dispose() => _backend.Dispose();
    }
}
