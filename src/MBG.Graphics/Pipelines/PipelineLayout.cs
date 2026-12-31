namespace MBG.Graphics.Pipelines
{
    public readonly record struct TextureBinding(string Name, int Slot);

    /// <summary>Immutable sampler2D input-name to texture/sampler slot contract.
    /// Names and slots must be unique. Every declaration must be active, and every active sampler must be declared.</summary>
    public sealed class PipelineLayout
    {
        public static readonly PipelineLayout Empty = new();

        public IReadOnlyList<TextureBinding> Textures { get; }

        public PipelineLayout(params TextureBinding[] textures)
        {
            ArgumentNullException.ThrowIfNull(textures);
            
            var copy = textures.ToArray();
            
            HashSet<string> names = [with(StringComparer.Ordinal)];
            HashSet<int> slots = [];

            foreach (var binding in copy)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(binding.Name);
                ArgumentOutOfRangeException.ThrowIfNegative(binding.Slot);
                if (!names.Add(binding.Name) || !slots.Add(binding.Slot)) throw new ArgumentException("Texture names and slots must be unique.", nameof(textures));
            }
            
            Textures = Array.AsReadOnly(copy);
        }

        public void ValidateSlots(int maxTextureSlots)
        {
            foreach (var binding in Textures)
                if (binding.Slot >= maxTextureSlots)
                    throw new ArgumentOutOfRangeException(nameof(maxTextureSlots), "Texture slot exceeds the device limit.");
        }
    }
}
