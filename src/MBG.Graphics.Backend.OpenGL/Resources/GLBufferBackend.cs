using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Backend.OpenGL.Devices;
using OpenTK.Graphics.OpenGL4;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Graphics.Backend.OpenGL.Resources
{
    internal sealed class GLBufferBackend : IBufferBackend
    {
        public int ByteSize { get; init; }
        public int ElementCount { get; init; }

        public BufferUsage Usage { get; init; }

        internal int Handle => _handle;

        private readonly int _handle;

        private readonly GLGraphicsDevice _device;

        private GLBufferBackend(GLGraphicsDevice device, int handle) => (_device, _handle) = (device, handle);

        internal static GLBufferBackend Create<T>(GLGraphicsDevice device, BufferUsage usage, ReadOnlySpan<T> data) where T : unmanaged
        {
            var byteSize = checked(data.Length * Unsafe.SizeOf<T>());
            device.MakeCurrent();
            var handle = GL.GenBuffer();

            const BufferTarget target = BufferTarget.CopyWriteBuffer;

            device.BindCopyWriteBuffer(handle);

            if (data.IsEmpty) GL.BufferData(target, byteSize, nint.Zero, BufferUsageHint.StaticDraw);
            else GL.BufferData(target, byteSize, ref MemoryMarshal.GetReference(data), BufferUsageHint.StaticDraw);
            
            return new(device, handle)
            {
                ElementCount = data.Length,
                ByteSize = byteSize,
                Usage = usage
            };
        }

        public void Update<T>(ReadOnlySpan<T> data, int elementOffset = 0) where T : unmanaged
        {
            ArgumentOutOfRangeException.ThrowIfNegative(elementOffset);
            if (elementOffset > ElementCount - data.Length) throw new ArgumentException("Update exceeds buffer size.", nameof(data));
            if (data.IsEmpty) return;

            int elementSize = Unsafe.SizeOf<T>();

            int size = checked(data.Length * elementSize);
            int offset = checked(elementOffset * elementSize);

            _device.MakeCurrent();
            _device.BindCopyWriteBuffer(_handle);
            GL.BufferSubData(BufferTarget.CopyWriteBuffer, offset, size, ref MemoryMarshal.GetReference(data));
        }

        public void Dispose() => _device.DeleteBuffer(this);
    }
}
