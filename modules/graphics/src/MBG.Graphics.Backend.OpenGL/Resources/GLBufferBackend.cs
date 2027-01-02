using MBG.Graphics.Backend.OpenGL.Devices;
using MBG.Graphics.Resources.Buffers;
using OpenTK.Graphics.OpenGL4;
using System.Runtime.InteropServices;

namespace MBG.Graphics.Backend.OpenGL.Resources
{
    internal sealed class GLBufferBackend : IBufferBackend
    {
        public int ByteSize { get; private set; }
        public BufferUpdateHint UpdateHint { get; init; }

        public BufferUsage Usage { get; init; }

        internal int Handle => _handle;

        private readonly int _handle;

        private readonly GLGraphicsDevice _device;

        private GLBufferBackend(GLGraphicsDevice device, int handle) => (_device, _handle) = (device, handle);

        private BufferUsageHint NativeHint => GetHint(UpdateHint);
        private static BufferUsageHint GetHint(BufferUpdateHint hint) => hint switch
        {
            BufferUpdateHint.Static => BufferUsageHint.StaticDraw,
            BufferUpdateHint.Dynamic => BufferUsageHint.DynamicDraw,
            BufferUpdateHint.Streaming => BufferUsageHint.StreamDraw,
            _ => throw new ArgumentOutOfRangeException(nameof(hint))
        };

        internal static GLBufferBackend Create(GLGraphicsDevice device, BufferUsage usage, int byteSize, ReadOnlySpan<byte> data, BufferUpdateHint updateHint)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(byteSize);
            if (!data.IsEmpty && data.Length != byteSize) throw new ArgumentException("Initial data size mismatch.");
            var hint = GetHint(updateHint);

            device.MakeCurrent();
            var handle = GL.GenBuffer();

            const BufferTarget target = BufferTarget.CopyWriteBuffer;

            GLBufferBackend buffer = new(device, handle)
            {
                UpdateHint = updateHint,
                ByteSize = byteSize,
                Usage = usage
            };
            try
            {
                device.BindCopyWriteBuffer(handle);

                if (data.IsEmpty) GL.BufferData(target, byteSize, nint.Zero, hint);
                else GL.BufferData(target, byteSize, ref MemoryMarshal.GetReference(data), hint);
                GLGraphicsDevice.CheckError("buffer creation");

                return buffer;
            }
            catch { buffer.Dispose(); throw; }
        }

        public void Update(ReadOnlySpan<byte> data, int byteOffset = 0)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(byteOffset);
            if (byteOffset > ByteSize - data.Length) throw new ArgumentException("Update exceeds buffer size.", nameof(data));
            if (data.IsEmpty) return;

            _device.MakeCurrent();
            _device.BindCopyWriteBuffer(_handle);

            if (UpdateHint == BufferUpdateHint.Streaming && byteOffset == 0 && data.Length == ByteSize)
                GL.BufferData(BufferTarget.CopyWriteBuffer, ByteSize, nint.Zero, NativeHint);

            GL.BufferSubData(BufferTarget.CopyWriteBuffer, byteOffset, data.Length, ref MemoryMarshal.GetReference(data));
        }

        public void Resize(int byteSize, BufferResizeMode mode = BufferResizeMode.Preserve)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(byteSize);

            if (byteSize == ByteSize) return;
            
            if (mode is not BufferResizeMode.Preserve and not BufferResizeMode.Discard)
                throw new ArgumentOutOfRangeException(nameof(mode));

            _device.MakeCurrent();

            const BufferTarget Read = BufferTarget.CopyReadBuffer;
            const BufferTarget Write = BufferTarget.CopyWriteBuffer;

            int copySize = mode == BufferResizeMode.Preserve ? Math.Min(ByteSize, byteSize) : 0;

            int temporaryHandle = 0;
            try
            {
                if (copySize > 0)
                {
                    temporaryHandle = GL.GenBuffer();

                    GL.BindBuffer(Write, temporaryHandle);
                    GL.BufferData(Write, copySize, nint.Zero, NativeHint);

                    GL.BindBuffer(Read, _handle);
                    GL.CopyBufferSubData(Read, Write, 0, 0, copySize);
                }

                GL.BindBuffer(Write, _handle);
                GL.BufferData(Write, byteSize, nint.Zero, NativeHint);

                if (copySize > 0)
                {
                    GL.BindBuffer(Read, temporaryHandle);
                    GL.CopyBufferSubData(Read, Write, 0, 0, copySize);
                }

                GLGraphicsDevice.CheckError("buffer resize");
            }
            finally
            {
                if (temporaryHandle != 0) GL.DeleteBuffer(temporaryHandle);
            }

            ByteSize = byteSize;
        }

        public void Dispose() => _device.DeleteBuffer(this);
    }
}
