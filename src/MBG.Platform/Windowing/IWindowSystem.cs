namespace MBG.Platform.Windows
{
    public interface IWindowSystem : IDisposable
    {
        IWindow CreateWindow(WindowCreateInfo info);

        void ProcessEvents();
        void WaitEvents();
    }
}
