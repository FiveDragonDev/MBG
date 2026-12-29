using MBG.Graphics.Resources.Buffers;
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

        private GLBufferBackend(int handle) => _handle = handle;

        internal static GLBufferBackend Create<T>(BufferUsage usage, ReadOnlySpan<T> data) where T : unmanaged
        {
            var byteSize = checked(data.Length * Unsafe.SizeOf<T>());
            var handle = GL.GenBuffer();

            const BufferTarget target = BufferTarget.CopyWriteBuffer;

            GL.BindBuffer(target, handle);

            if (data.IsEmpty) GL.BufferData(target, byteSize, nint.Zero, BufferUsageHint.StaticDraw);
            else GL.BufferData(target, byteSize, ref MemoryMarshal.GetReference(data), BufferUsageHint.StaticDraw);
            
            GL.BindBuffer(target, 0);

            return new(handle)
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

            GL.BindBuffer(BufferTarget.CopyWriteBuffer, _handle);
            GL.BufferSubData(BufferTarget.CopyWriteBuffer, offset, size, ref MemoryMarshal.GetReference(data));
            GL.BindBuffer(BufferTarget.CopyWriteBuffer, 0);
        }

        public void Dispose() => GL.DeleteBuffer(_handle);
    }
}
