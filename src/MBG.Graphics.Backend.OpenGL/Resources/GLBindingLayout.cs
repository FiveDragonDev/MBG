using MBG.Graphics.Pipelines;

namespace MBG.Graphics.Backend.OpenGL.Resources
{
    internal readonly record struct GLTextureInput(string Name, int Location, bool Supported);

    internal sealed class GLBindingLayout
    {
        private readonly (int Location, int Slot)[] _bindings;

        internal GLBindingLayout(PipelineLayout layout, IReadOnlyList<GLTextureInput> inputs, int maxSlots)
        {
            layout.ValidateSlots(maxSlots);
            if (inputs.Any(input => !input.Supported)) throw new NotSupportedException("Only scalar sampler2D inputs are supported.");

            var active = inputs.ToDictionary(input => input.Name, StringComparer.Ordinal);
            _bindings = new (int, int)[layout.Textures.Count];
            for (int i = 0; i < layout.Textures.Count; i++)
            {
                var binding = layout.Textures[i];
                if (!active.Remove(binding.Name, out var input) || input.Location < 0)
                    throw new ArgumentException($"Texture input '{binding.Name}' is missing, inactive, or not a sampler2D.");

                _bindings[i] = (input.Location, binding.Slot);
            }

            if (active.Count != 0) throw new ArgumentException("Every active texture input must be declared in the pipeline layout.");
        }

        internal void Apply(Action<int, int> uniform)
        {
            foreach (var (location, slot) in _bindings) uniform(location, slot);
        }
    }
}
