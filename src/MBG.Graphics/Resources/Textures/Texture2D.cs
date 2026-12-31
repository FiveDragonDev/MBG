using MBG.Graphics.Devices;

namespace MBG.Graphics.Resources.Textures
{
    public interface ITexture2DBackend : IDisposable
    {
        int Width { get; }
        int Height { get; }
        TextureFormat Format { get; }

        void Update(ReadOnlySpan<byte> data, int x, int y, int width, int height);
    }

    public sealed class Texture2D : GraphicsResource
    {
        public int Width => _backend.Width;
        public int Height => _backend.Height;
        public TextureFormat Format => _backend.Format;
        public TextureUsage Usage { get; }

        internal readonly ITexture2DBackend _backend;

        internal Texture2D(GraphicsDevice device, ITexture2DBackend backend, TextureUsage usage) : base(device, backend)
        {
            ArgumentNullException.ThrowIfNull(backend);
            _backend = backend;
            Usage = usage;
        }

        public void Update(ReadOnlySpan<byte> data) => Update(data, 0, 0, Width, Height);

        /// <summary>Replaces a rectangle using tightly packed rows in the texture's format.</summary>
        public void Update(ReadOnlySpan<byte> data, int x, int y, int width, int height)
        {
            ValidateUpdate(data, x, y, width, height);
            _backend.Update(data, x, y, width, height);
        }

        internal void ValidateUpdate(ReadOnlySpan<byte> data, int x, int y, int width, int height)
        {
            EnsureAvailable();
            ArgumentOutOfRangeException.ThrowIfNegative(x);
            ArgumentOutOfRangeException.ThrowIfNegative(y);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
            if (x > Width - width || y > Height - height)
                throw new ArgumentException("Update exceeds texture size.");
            if (data.Length != checked(width * height * Format.GetSizeInBytes()))
                throw new ArgumentException("Data size must match the texture region.", nameof(data));
        }
    }
}
