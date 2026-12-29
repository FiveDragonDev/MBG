using MBG.Graphics.Devices;

namespace MBG.Graphics.Resources.Shaders
{
    public interface IShaderProgramBackend : IDisposable
    {
        void SetTextureSlot(string name, int slot);
    }

    public sealed class ShaderProgram : GraphicsResource
    {
        internal readonly IShaderProgramBackend _backend;

        internal ShaderProgram(GraphicsDevice device, IShaderProgramBackend backend) : base(device) => _backend = backend;

        /// <summary>Assigns a named shader texture input to a slot. Configure before submission.</summary>
        public void SetTextureSlot(string name, int slot)
        {
            EnsureAvailable();
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentOutOfRangeException.ThrowIfNegative(slot);
            _backend.SetTextureSlot(name, slot);
        }

        protected override void DisposeCore() => _backend.Dispose();
    }
}
