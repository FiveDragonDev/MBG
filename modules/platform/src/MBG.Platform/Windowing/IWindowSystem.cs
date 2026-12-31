namespace MBG.Platform.Windowing
{
    public interface IWindowSystem : IDisposable
    {
        IWindow CreateWindow(WindowCreateInfo info);

        void ProcessEvents();
        void WaitEvents();
    }
}
