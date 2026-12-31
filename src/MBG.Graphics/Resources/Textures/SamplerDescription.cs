namespace MBG.Graphics.Resources.Textures
{
    public sealed record SamplerDescription
    {
        public TextureFilter Filter { get; init; } = TextureFilter.Linear;
        public TextureAddressMode AddressMode { get; init; } = TextureAddressMode.Repeat;

        internal void Validate()
        {
            if (!Enum.IsDefined(Filter)) throw new ArgumentOutOfRangeException(nameof(Filter));
            if (!Enum.IsDefined(AddressMode)) throw new ArgumentOutOfRangeException(nameof(AddressMode));
        }
    }
}
