using MBG.Graphics.Backend.OpenGL.Devices;
using MBG.Graphics.Resources.Textures;
using OpenTK.Graphics.OpenGL4;

namespace MBG.Graphics.Backend.OpenGL.Resources
{
    internal sealed class GLSamplerBackend : ISamplerBackend
    {
        internal int Handle { get; }

        private readonly GLGraphicsDevice _device;

        internal GLSamplerBackend(GLGraphicsDevice device, SamplerDescription description)
        {
            _device = device;
            device.MakeCurrent();
            Handle = GL.GenSampler();

            try
            {
                int filter = description.Filter switch
                {
                    TextureFilter.Linear => (int)TextureMinFilter.Linear,
                    TextureFilter.Nearest => (int)TextureMinFilter.Nearest,
                    _ => throw new ArgumentOutOfRangeException(nameof(description))
                };

                int wrap = description.AddressMode switch
                {
                    TextureAddressMode.Repeat => (int)TextureWrapMode.Repeat,
                    TextureAddressMode.ClampToEdge => (int)TextureWrapMode.ClampToEdge,
                    TextureAddressMode.MirroredRepeat => (int)TextureWrapMode.MirroredRepeat,
                    _ => throw new ArgumentOutOfRangeException(nameof(description))
                };

                GL.SamplerParameter(Handle, SamplerParameterName.TextureMinFilter, filter);
                GL.SamplerParameter(Handle, SamplerParameterName.TextureMagFilter, filter);
                GL.SamplerParameter(Handle, SamplerParameterName.TextureWrapS, wrap);
                GL.SamplerParameter(Handle, SamplerParameterName.TextureWrapT, wrap);
                GLGraphicsDevice.CheckError("sampler creation");
            }
            catch
            {
                GL.DeleteSampler(Handle);
                throw;
            }
        }

        public void Dispose() => _device.DeleteSampler(Handle);
    }
}
