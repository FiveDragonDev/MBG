using MBG.Graphics.Devices;

namespace MBG.Graphics.Resources
{
    public abstract class GraphicsResource : IDisposable
    {
        internal GraphicsDevice Device { get; }

        internal GraphicsResource(GraphicsDevice device)
        {
            ArgumentNullException.ThrowIfNull(device);
            Device = device;
        }

        public abstract void Dispose();
    }
}
