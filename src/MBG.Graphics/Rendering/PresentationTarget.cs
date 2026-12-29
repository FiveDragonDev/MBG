using MBG.Graphics.Devices;

namespace MBG.Graphics.Rendering
{
    public sealed class PresentationTarget
    {
        public int Width { get; private set; }
        public int Height { get; private set; }

        internal GraphicsDevice Device { get; }

        private bool _ready;

        internal PresentationTarget(GraphicsDevice device) => Device = device;

        public void Resize(int width, int height)
        {
            Device.EnsureAvailable();
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

            Width = width;
            Height = height;
        }

        internal void EnsureReadyToSubmit()
        {
            if (_ready) throw new InvalidOperationException("Present the previous submission first.");
        }

        internal void MarkSubmitted() => _ready = true;

        public void Present(PresentMode mode = PresentMode.VSync)
        {
            Device.EnsureAvailable();
            if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
            if (!_ready) throw new InvalidOperationException("Submit rendering commands before presenting.");

            Device._backend.Present(mode);
            _ready = false;
        }
    }
}
