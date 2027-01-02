using MBG.Graphics.Devices;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Graphics.Resources.Buffers
{
    public enum BufferResizeMode
    {
        Preserve,
        Discard
    }

    public interface IBufferBackend : IDisposable
    {
        int ByteSize { get; }
        BufferUsage Usage { get; }
        BufferUpdateHint UpdateHint { get; }

        /// <summary>Consumes/copies bytes synchronously; never retains caller memory.</summary>
        void Update(ReadOnlySpan<byte> data, int byteOffset = 0);

        void Resize(int byteSize, BufferResizeMode mode = BufferResizeMode.Preserve);
    }

    public sealed class Buffer<T> : GraphicsResource where T : unmanaged
    {
        public int ByteSize => _backend.ByteSize;
        public int ElementCount => ByteSize / Unsafe.SizeOf<T>();

        public BufferUsage Usage => _backend.Usage;
        public BufferUpdateHint UpdateHint => _backend.UpdateHint;

        private readonly IBufferBackend _backend;

        internal Buffer(GraphicsDevice device, IBufferBackend backend) : base(device, backend)
        {
            ArgumentNullException.ThrowIfNull(backend);
            _backend = backend;
        }

        public void Update(ReadOnlySpan<T> data, int elementOffset = 0)
        {
            ValidateUpdate(data, elementOffset);
            _backend.Update(MemoryMarshal.AsBytes(data), checked(elementOffset * Unsafe.SizeOf<T>()));
        }

        public void Resize(int elementCount, BufferResizeMode mode = BufferResizeMode.Preserve)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(elementCount);
            _backend.Resize(checked(elementCount * Unsafe.SizeOf<T>()), mode);
        }

        internal void ValidateUpdate(ReadOnlySpan<T> data, int elementOffset)
        {
            EnsureAvailable();
            ArgumentOutOfRangeException.ThrowIfNegative(elementOffset);
            if (elementOffset > ElementCount - data.Length)
                throw new ArgumentException("Update exceeds buffer size.", nameof(data));
        }
    }
}
