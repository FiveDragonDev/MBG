using MBG.Graphics.Backend.OpenGL.Devices;
using MBG.Graphics.Devices;
using MBG.Graphics.Rendering;
using MBG.Platform.Windowing;

namespace MBG.Graphics.Backend.OpenGL
{
    /// <summary>Shares an immutable request between OpenGL window creation and device verification.</summary>
    public sealed class OpenGLBackend
    {
        public OpenGLOptions Options { get; }

        public OpenGLBackend(OpenGLOptions? options = null)
        {
            Options = options ?? new();
            Options.Validate();
        }

        public IOpenGLWindow CreateWindow(IOpenGLWindowSystem windowSystem, WindowCreateInfo info) =>
            windowSystem.CreateOpenGLWindow(info, new()
            {
                RequestedVersion = Options.RequestedVersion,
                Profile = Options.Profile == OpenGLProfile.Core ? OpenGLContextProfile.Core : OpenGLContextProfile.Compatibility,
                DebugContext = Options.DebugContext, ForwardCompatible = Options.ForwardCompatible,
                DepthBits = Options.DepthBits, StencilBits = Options.StencilBits,
                SrgbCapable = Options.SrgbCapable, Samples = Options.Samples
            });
        public GraphicsDevice CreateDevice(IOpenGLWindow window) => GLGraphicsDevice.CreateGLDevice(window, Options);

        /// <summary>Creates the sole surface for the device's original context/window. Context sharing is unsupported.</summary>
        public PresentationSurface CreateSurface(GraphicsDevice device, IWindow window)
        {
            device.EnsureAvailable();
            if (device.Backend is not GLGraphicsDevice gl) throw new ArgumentException("An OpenGL device is required.");
            return gl.CreateSurface(device, window);
        }

    }
}
