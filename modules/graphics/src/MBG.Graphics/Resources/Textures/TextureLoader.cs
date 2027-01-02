using MBG.Graphics.Devices;
using StbImageSharp;

namespace MBG.Graphics.Resources.Textures
{
    public static class TextureLoader
    {
        public static Texture2D FromStream(GraphicsDevice device, Stream stream, TextureFormat format = TextureFormat.RGBA8)
        {
            ArgumentNullException.ThrowIfNull(device);
            ArgumentNullException.ThrowIfNull(stream);

            var components = format switch
            {
                TextureFormat.RGB8 => ColorComponents.RedGreenBlue,
                TextureFormat.RGBA8 => ColorComponents.RedGreenBlueAlpha,

                _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
            };

            var img = ImageResult.FromStream(stream, components);

            return device.CreateTexture2D(img.Width, img.Height, format, img.Data);
        }
    }
}
