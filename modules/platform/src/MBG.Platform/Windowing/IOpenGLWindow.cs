namespace MBG.Platform.Windowing
{
    public enum OpenGLContextProfile : byte { Core, Compatibility }

    public sealed record OpenGLContextOptions
    {
        public Version RequestedVersion { get; init; } = new(3, 3);
        public OpenGLContextProfile Profile { get; init; } = OpenGLContextProfile.Core;
        public bool DebugContext { get; init; }
        public bool ForwardCompatible { get; init; } = true;
        public int DepthBits { get; init; } = 24;
        public int StencilBits { get; init; } = 8;
        public bool SrgbCapable { get; init; }
        public int Samples { get; init; }
    }

    public interface IOpenGLWindow : IWindow
    {
        bool HasOpenGLContext { get; }
        long FramebufferGeneration { get; }

        nint GetProcAddress(string name);
        void MakeContextCurrent();
        
        void SetSwapInterval(int interval);
        void SwapBuffers();
    }

    public interface IOpenGLWindowSystem : IWindowSystem
    {
        IOpenGLWindow CreateOpenGLWindow(WindowCreateInfo info, OpenGLContextOptions options);
    }
}
