using Hexa.NET.GLFW;

namespace MBG.Platform.Windows.GLFWBackend
{
    public sealed class GLFWWindowSystem : IWindowSystem
    {
        public GLFWWindowSystem()
        {
            if (GLFW.Init() == 0) throw new Exception("GLFW init failed.");
        }

        public IWindow CreateWindow(WindowCreateInfo info) => GLFWWindow.Create(info);

        public void ProcessEvents() => GLFW.PollEvents();
        public void WaitEvents() => GLFW.WaitEvents();

        public void Dispose() => GLFW.Terminate();
    }
}
