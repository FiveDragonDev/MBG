using MBG.Graphics.Devices;

namespace MBG.Graphics.Resources
{
    // Single-threaded. Registry membership does not count as a reference.
    internal sealed class ResourceLifetime
    {
        internal static class Cleanup
        {
            internal static void Run(IEnumerable<Action> actions)
            {
                List<Exception>? errors = null;
                foreach (var action in actions)
                {
                    try { action(); }
                    catch (Exception error) { (errors ??= []).Add(error); }
                }

                if (errors is not null) throw new AggregateException(errors);
            }
        }

        internal bool OwnerReleased { get; private set; }

        internal IDisposable Backend => _backend;

        private readonly GraphicsDevice _device;
        private readonly IDisposable _backend;
        private readonly ResourceLifetime[] _dependencies;

        private int _references = 1;

        internal ResourceLifetime(GraphicsDevice device, IDisposable backend, params ResourceLifetime[] dependencies)
        {
            _device = device;
            _backend = backend;
            _dependencies = dependencies;
            foreach (var dependency in dependencies) dependency.Retain();
            device.Register(this);
        }

        internal void Retain()
        {
            ObjectDisposedException.ThrowIf(_references == 0, this);
            checked { _references++; }
        }

        internal void ReleaseOwner()
        {
            if (OwnerReleased) return;
            OwnerReleased = true;
            Release();
        }

        internal void Release()
        {
            if (--_references != 0) return;
            _device.Unregister(this);
            Cleanup.Run([_backend.Dispose, .. _dependencies.Select<ResourceLifetime, Action>(d => d.Release)]);
        }
    }
}
