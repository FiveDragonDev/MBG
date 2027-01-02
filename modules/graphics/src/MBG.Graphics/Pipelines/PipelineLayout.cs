namespace MBG.Graphics.Pipelines
{
    public readonly record struct TextureBinding(string Name, int Slot);
    public readonly record struct UniformBinding(string Name, int Slot, int SizeInBytes);

    /// <summary>Immutable sampler2D input-name to texture/sampler slot contract.
    /// Names and slots must be unique. Every declaration must be active, and every active sampler must be declared.</summary>
    public sealed class PipelineLayout
    {
        public static readonly PipelineLayout Empty = new([], []);

        public IReadOnlyList<TextureBinding> Textures { get; }
        public IReadOnlyList<UniformBinding> Uniforms { get; }

        public PipelineLayout(ReadOnlySpan<TextureBinding> textures, ReadOnlySpan<UniformBinding> uniforms)
        {
            // ArgumentNullException.ThrowIfNull(textures);
            // ArgumentNullException.ThrowIfNull(uniforms);

            TextureBinding[] textureCopy = [.. textures];
            UniformBinding[] uniformCopy = [.. uniforms];

            HashSet<string> names = [with(StringComparer.Ordinal)];
            HashSet<int> slots = [];

            foreach (var binding in textureCopy)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(binding.Name);
                ArgumentOutOfRangeException.ThrowIfNegative(binding.Slot);
                if (!names.Add(binding.Name) || !slots.Add(binding.Slot)) throw new ArgumentException("Texture names and slots must be unique.", nameof(textures));
            }

            names.Clear();
            slots.Clear();
            foreach (var binding in uniformCopy)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(binding.Name);
                ArgumentOutOfRangeException.ThrowIfNegative(binding.Slot);
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(binding.SizeInBytes);
                if (!names.Add(binding.Name) || !slots.Add(binding.Slot)) throw new ArgumentException("Uniform names and slots must be unique.", nameof(uniforms));
            }

            Textures = Array.AsReadOnly(textureCopy);
            Uniforms = Array.AsReadOnly(uniformCopy);
        }

        public PipelineLayout(params ReadOnlySpan<TextureBinding> textures)
        {
            TextureBinding[] textureCopy = [.. textures];

            HashSet<string> names = [with(StringComparer.Ordinal)];
            HashSet<int> slots = [];

            foreach (var binding in textureCopy)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(binding.Name);
                ArgumentOutOfRangeException.ThrowIfNegative(binding.Slot);
                if (!names.Add(binding.Name) || !slots.Add(binding.Slot)) throw new ArgumentException("Texture names and slots must be unique.", nameof(textures));
            }

            Textures = Array.AsReadOnly(textureCopy);
            Uniforms = [];
        }

        public PipelineLayout(params ReadOnlySpan<UniformBinding> uniforms)
        {
            UniformBinding[] uniformCopy = [.. uniforms];

            HashSet<string> names = [with(StringComparer.Ordinal)];
            HashSet<int> slots = [];

            foreach (var binding in uniformCopy)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(binding.Name);
                ArgumentOutOfRangeException.ThrowIfNegative(binding.Slot);
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(binding.SizeInBytes);
                if (!names.Add(binding.Name) || !slots.Add(binding.Slot)) throw new ArgumentException("Uniform names and slots must be unique.", nameof(uniforms));
            }

            Textures = [];
            Uniforms = Array.AsReadOnly(uniformCopy);
        }

        public void ValidateSlots(int maxTextureSlots)
        {
            foreach (var binding in Textures)
                if (binding.Slot >= maxTextureSlots)
                    throw new ArgumentOutOfRangeException(nameof(maxTextureSlots), "Texture slot exceeds the device limit.");
        }
    }
}
