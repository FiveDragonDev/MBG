using MBG.Graphics.Resources.Textures;
using MBG.Graphics.Backend.OpenGL.Devices;
using OpenTK.Graphics.OpenGL4;
using System.Runtime.InteropServices;

namespace MBG.Graphics.Backend.OpenGL.Resources
{
    internal sealed class GLTexture2DBackend : ITexture2DBackend
    {
        public int Width { get; }
        public int Height { get; }
        public TextureFormat Format { get; }

        internal int Handle { get; }

        private readonly GLGraphicsDevice _device;

        private GLTexture2DBackend(GLGraphicsDevice device, int handle, int width, int height, TextureFormat format)
        {
            _device = device;
            Handle = handle;
            Width = width;
            Height = height;
            Format = format;
        }

        internal static GLTexture2DBackend Create(GLGraphicsDevice device, int width, int height, TextureFormat format, ReadOnlySpan<byte> data,
            TextureFilter filter, TextureAddressMode addressMode)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
            int byteSize = checked(width * height * format.GetSizeInBytes());
            if (!data.IsEmpty && data.Length != byteSize)
                throw new ArgumentException("Data size must match the texture size.", nameof(data));
            int maxSize = device.MaxTextureSize;
            if (width > maxSize || height > maxSize)
                throw new ArgumentException("Texture size exceeds the device limit.");

            var (storage, pixels) = GetFormat(format);
            int sampling = filter switch
            {
                TextureFilter.Nearest => (int)TextureMinFilter.Nearest,
                TextureFilter.Linear => (int)TextureMinFilter.Linear,
                _ => throw new ArgumentOutOfRangeException(nameof(filter))
            };
            int wrap = addressMode switch
            {
                TextureAddressMode.Repeat => (int)TextureWrapMode.Repeat,
                TextureAddressMode.ClampToEdge => (int)TextureWrapMode.ClampToEdge,
                TextureAddressMode.MirroredRepeat => (int)TextureWrapMode.MirroredRepeat,
                _ => throw new ArgumentOutOfRangeException(nameof(addressMode))
            };

            device.MakeCurrent();
            int previous = GL.GetInteger(GetPName.TextureBinding2D);
            int alignment = GL.GetInteger(GetPName.UnpackAlignment);
            int handle = GL.GenTexture();
            try
            {
                GL.BindTexture(TextureTarget.Texture2D, handle);
                GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, sampling);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, sampling);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, wrap);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, wrap);
                if (data.IsEmpty)
                    GL.TexImage2D(TextureTarget.Texture2D, 0, storage, width, height, 0, pixels, PixelType.UnsignedByte, nint.Zero);
                else
                    GL.TexImage2D(TextureTarget.Texture2D, 0, storage, width, height, 0, pixels, PixelType.UnsignedByte,
                        ref MemoryMarshal.GetReference(data));
                return new(device, handle, width, height, format);
            }
            catch
            {
                GL.DeleteTexture(handle);
                throw;
            }
            finally
            {
                GL.PixelStore(PixelStoreParameter.UnpackAlignment, alignment);
                GL.BindTexture(TextureTarget.Texture2D, previous);
            }
        }

        public void Update(ReadOnlySpan<byte> data, int x, int y, int width, int height)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(x);
            ArgumentOutOfRangeException.ThrowIfNegative(y);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
            if (x > Width - width || y > Height - height)
                throw new ArgumentException("Update exceeds texture size.");
            if (data.Length != checked(width * height * Format.GetSizeInBytes()))
                throw new ArgumentException("Data size must match the texture region.", nameof(data));

            _device.MakeCurrent();
            int previous = GL.GetInteger(GetPName.TextureBinding2D);
            int alignment = GL.GetInteger(GetPName.UnpackAlignment);
            try
            {
                GL.BindTexture(TextureTarget.Texture2D, Handle);
                GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
                GL.TexSubImage2D(TextureTarget.Texture2D, 0, x, y, width, height, GetFormat(Format).Pixels,
                    PixelType.UnsignedByte, ref MemoryMarshal.GetReference(data));
            }
            finally
            {
                GL.PixelStore(PixelStoreParameter.UnpackAlignment, alignment);
                GL.BindTexture(TextureTarget.Texture2D, previous);
            }
        }

        private static (PixelInternalFormat Storage, PixelFormat Pixels) GetFormat(TextureFormat format) => format switch
        {
            TextureFormat.R8 => (PixelInternalFormat.R8, PixelFormat.Red),
            TextureFormat.RG8 => (PixelInternalFormat.Rg8, PixelFormat.Rg),
            TextureFormat.RGB8 => (PixelInternalFormat.Rgb8, PixelFormat.Rgb),
            TextureFormat.RGBA8 => (PixelInternalFormat.Rgba8, PixelFormat.Rgba),
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };

        public void Dispose() => _device.DeleteTexture(Handle);
    }
}
