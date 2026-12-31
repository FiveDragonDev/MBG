namespace MBG.Graphics.Resources.Textures
{
    public enum TextureFormat { R8, RG8, RGB8, RGBA8, Depth32Float }
    public enum TextureFilter { Nearest, Linear }
    public enum TextureAddressMode { Repeat, ClampToEdge, MirroredRepeat }

    public static class TextureFormatHelper
    {
        public static int GetSizeInBytes(this TextureFormat format) => format switch
        {
            TextureFormat.R8 => 1,
            TextureFormat.RG8 => 2,
            TextureFormat.RGB8 => 3,
            TextureFormat.RGBA8 => 4,
            TextureFormat.Depth32Float => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
    }
}
