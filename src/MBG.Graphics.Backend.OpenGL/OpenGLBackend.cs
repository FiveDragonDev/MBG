using Hexa.NET.GLFW;
using MBG.Graphics.Backend.OpenGL.Devices;
using MBG.Graphics.Devices;
using MBG.Platform.Windowing.GLFWBackend;
using MBG.Platform.Windowing;
using MBG.Graphics.Rendering;

namespace MBG.Graphics.Backend.OpenGL
{
    /// <summary>Shares an immutable request between GLFW window creation and device verification.</summary>
    public sealed class OpenGLBackend
    {
        public OpenGLOptions Options { get; }

        public OpenGLBackend(OpenGLOptions? options = null)
        {
            Options = options ?? new();
            Options.Validate();
        }

        public GLFWWindowSystem CreateWindowSystem() => new(ConfigureWindow);
        public GraphicsDevice CreateDevice(IWindow window) => GLGraphicsDevice.CreateGLDevice(window, Options);

        /// <summary>Creates the sole surface for the device's original context/window. Context sharing is unsupported.</summary>
        public PresentationSurface CreateSurface(GraphicsDevice device, IWindow window)
        {
            device.EnsureAvailable();
            if (device._backend is not GLGraphicsDevice gl) throw new ArgumentException("An OpenGL device is required.");
            return gl.CreateSurface(device, window);
        }

        /// <summary>Low-level composition hook. Called by GLFWWindowSystem after resetting hints.</summary>
        public void ConfigureWindow()
        {
            GLFW.WindowHint(GLFW.GLFW_CLIENT_API, GLFW.GLFW_OPENGL_API);
            GLFW.WindowHint(GLFW.GLFW_CONTEXT_VERSION_MAJOR, Options.RequestedVersion.Major);
            GLFW.WindowHint(GLFW.GLFW_CONTEXT_VERSION_MINOR, Options.RequestedVersion.Minor);
            GLFW.WindowHint(GLFW.GLFW_OPENGL_PROFILE, Options.Profile == OpenGLProfile.Core ?
                GLFW.GLFW_OPENGL_CORE_PROFILE : GLFW.GLFW_OPENGL_COMPAT_PROFILE);
            GLFW.WindowHint(GLFW.GLFW_OPENGL_DEBUG_CONTEXT, Options.DebugContext ? 1 : 0);
            GLFW.WindowHint(GLFW.GLFW_OPENGL_FORWARD_COMPAT, Options.ForwardCompatible ? 1 : 0);
            GLFW.WindowHint(GLFW.GLFW_DEPTH_BITS, Options.DepthBits);
            GLFW.WindowHint(GLFW.GLFW_STENCIL_BITS, Options.StencilBits);
            GLFW.WindowHint(GLFW.GLFW_SRGB_CAPABLE, Options.SrgbCapable ? 1 : 0);
            GLFW.WindowHint(GLFW.GLFW_SAMPLES, Options.Samples);
        }
    }
}
