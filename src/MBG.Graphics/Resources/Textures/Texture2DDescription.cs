namespace MBG.Graphics.Resources.Textures
{
    [Flags]
    public enum TextureUsage { Sampled = 1, RenderTarget = 2 }

    public sealed record Texture2DDescription(int Width, int Height, TextureFormat Format)
    {
        public TextureUsage Usage { get; init; } = TextureUsage.Sampled;
    }
}
