using MBG.Graphics.Devices;

namespace MBG.Graphics.Resources.Textures
{
    public interface ISamplerBackend : IDisposable { }

    public sealed class Sampler : GraphicsResource
    {
        public SamplerDescription Description { get; }

        internal Sampler(GraphicsDevice device, ISamplerBackend backend, SamplerDescription description) :
            base(device, backend) => Description = description;
    }
}
