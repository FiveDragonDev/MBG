using MBG.Graphics.Devices;

namespace MBG.Graphics.Resources.Buffers
{
    internal interface IBufferBackend : IDisposable
    {
        int ByteSize { get; }
        int ElementCount { get; }

        BufferUsage Usage { get; }

        void Update<T>(ReadOnlySpan<T> data, int elementOffset = 0) where T : unmanaged;
    }

    public sealed class Buffer<T> : GraphicsResource where T : unmanaged
    {
        public int ByteSize => _backend.ByteSize;
        public int ElementCount => _backend.ElementCount;

        public BufferUsage Usage => _backend.Usage;

        internal readonly IBufferBackend _backend;

        internal Buffer(GraphicsDevice device, IBufferBackend backend) : base(device)
        {
            ArgumentNullException.ThrowIfNull(backend);
            _backend = backend;
        }

        public void Update(ReadOnlySpan<T> data, int elementOffset = 0) => _backend.Update(data, elementOffset);

        public override void Dispose() => _backend.Dispose();
    }
}
