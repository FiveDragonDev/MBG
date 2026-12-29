using MBG.Graphics.Devices;

namespace MBG.Graphics.Resources.Buffers
{
    public interface IBufferBackend : IDisposable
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

        public void Update(ReadOnlySpan<T> data, int elementOffset = 0)
        {
            EnsureAvailable();
            ArgumentOutOfRangeException.ThrowIfNegative(elementOffset);
            if (elementOffset > ElementCount - data.Length)
                throw new ArgumentException("Update exceeds buffer size.", nameof(data));

            _backend.Update(data, elementOffset);
        }

        protected override void DisposeCore() => _backend.Dispose();
    }
}
