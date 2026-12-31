using System.Diagnostics.CodeAnalysis;
using MBG.Graphics.Devices;

namespace MBG.Graphics.Rendering
{
    /// <summary>Generation changes on every drawable resize/recreation.</summary>
    public readonly record struct DrawableInfo(int Width, int Height, long Generation, bool HasDepth = false);

    public interface IPresentationSurfaceBackend : IDisposable
    {
        DrawableInfo GetDrawable();

        void Present(PresentMode mode);
    }

    /// <summary>Single-threaded drawable. Dispose before its device and native window.</summary>
    public sealed class PresentationSurface : IDisposable
    {
        internal GraphicsDevice Device { get; }

        private readonly IPresentationSurfaceBackend _backend;
        
        private PresentationFrame? _active;
        private bool _disposed;

        public PresentationSurface(GraphicsDevice device, IPresentationSurfaceBackend backend)
        {
            ArgumentNullException.ThrowIfNull(device);
            ArgumentNullException.ThrowIfNull(backend);
        
            device.EnsureAvailable();
            
            Device = device;
            _backend = backend;
            
            device.RegisterWork(this);
        }

        public bool TryAcquireFrame([NotNullWhen(true)] out PresentationFrame? frame)
        {
            EnsureAvailable();
            
            if (_active is not null) throw new InvalidOperationException("Finish the acquired frame first.");
            
            var drawable = _backend.GetDrawable();
            frame = null;
            
            if (drawable.Width <= 0 || drawable.Height <= 0) return false;
            frame = _active = new(this, drawable);
            
            return true;
        }

        private void EnsureAvailable()
        {
            Device.EnsureAvailable();
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        internal void Validate(PresentationFrame frame, bool queryDrawable)
        {
            EnsureAvailable();
            if (_active != frame) throw new InvalidOperationException("The presentation frame is no longer active.");
            if (queryDrawable && _backend.GetDrawable() != frame.Drawable)
                throw new InvalidOperationException("The drawable changed. Cancel this frame and acquire a new one.");
        }

        internal void Present(PresentationFrame frame, PresentMode mode)
        {
            if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
            Validate(frame, true);
            _active = null; // A native presentation attempt is terminal even on failure.
            _backend.Present(mode);
        }

        internal void Cancel(PresentationFrame frame)
        {
            if (!Device.IsDisposed) Device.EnsureAvailable();
            if (_active == frame) _active = null;
        }

        public void Dispose()
        {
            if (_disposed) return;
            if (!Device.IsDisposed) Device.EnsureAvailable();
            _disposed = true;
            _active = null;
            Device.UnregisterWork(this);
            _backend.Dispose();
        }
    }

    public sealed class PresentationFrame : IDisposable
    {
        internal PresentationSurface Surface { get; }
        internal DrawableInfo Drawable { get; }
        public PresentationTarget ColorTarget { get; }

        internal PresentationFrame(PresentationSurface surface, DrawableInfo drawable)
        {
            Surface = surface;
            Drawable = drawable;
            ColorTarget = new(this);
        }
        
        /// <summary>Single-use; allowed without submissions. Does not wait for GPU completion.</summary>
        public void Present(PresentMode mode = PresentMode.VSync) => Surface.Present(this, mode);
        
        public void Dispose() => Surface.Cancel(this);
    }

    /// <summary>A frame-scoped capability, not a persistent texture resource.</summary>
    public sealed class PresentationTarget
    {
        internal GraphicsDevice Device => Frame.Surface.Device;
        public int Width => Frame.Drawable.Width;
        public int Height => Frame.Drawable.Height;
        
        internal PresentationFrame Frame { get; }

        internal PresentationTarget(PresentationFrame frame) => Frame = frame;

        internal void Validate(bool queryDrawable) => Frame.Surface.Validate(Frame, queryDrawable);
    }
}
