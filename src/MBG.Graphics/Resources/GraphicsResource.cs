using MBG.Graphics.Devices;

namespace MBG.Graphics.Resources
{
    public abstract class GraphicsResource : IDisposable
    {
        public GraphicsDevice Device { get; }

        public bool IsDisposed { get; private set; }

        internal GraphicsResource(GraphicsDevice device)
        {
            ArgumentNullException.ThrowIfNull(device);
            Device = device;
            device.Register(this);
        }

        internal void EnsureAvailable()
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            Device.EnsureAvailable();
        }

        protected abstract void DisposeCore();

        public void Dispose()
        {
            if (IsDisposed) return;
            
            Device.EnsureAvailable();
            
            DisposeCore();
            IsDisposed = true;
            Device.Unregister(this);

            GC.SuppressFinalize(this);
        }
    }
}
