using MBG.Graphics.Devices;

namespace MBG.Graphics.Resources
{
    public abstract class GraphicsResource : IDisposable
    {
        public GraphicsDevice Device { get; }

        public bool IsDisposed => Lifetime.OwnerReleased || Device.IsDisposed;

        internal ResourceLifetime Lifetime { get; }

        internal GraphicsResource(GraphicsDevice device, IDisposable backend, params ResourceLifetime[] dependencies)
        {
            ArgumentNullException.ThrowIfNull(device);
            Device = device;
            Lifetime = new(device, backend, dependencies);
        }

        internal void EnsureAvailable()
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            Device.EnsureAvailable();
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            
            Device.EnsureAvailable();
            
            Lifetime.ReleaseOwner();

            GC.SuppressFinalize(this);
        }
    }
}
