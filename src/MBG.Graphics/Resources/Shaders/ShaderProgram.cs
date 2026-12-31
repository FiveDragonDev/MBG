using MBG.Graphics.Devices;

namespace MBG.Graphics.Resources.Shaders
{
    public interface IShaderProgramBackend : IDisposable;

    public sealed class ShaderProgram : GraphicsResource
    {
        internal readonly IShaderProgramBackend _backend;

        internal ShaderProgram(GraphicsDevice device, IShaderProgramBackend backend) : base(device, backend) => _backend = backend;
    }
}
