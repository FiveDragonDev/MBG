using Hexa.NET.GLFW;

namespace MBG.Platform.Windows
{
    public interface IWindow : IDisposable
    {
        string Title { get; set; }

        int Width { get; }
        int Height { get; }

        int FramebufferWidth { get; }
        int FramebufferHeight { get; }

        bool IsFocused { get; }
        bool IsVisible { get; }
        bool IsOpen { get; }

        WindowState State { get; set; }

        void Show();
        void Hide();
        void Close();

        ReadOnlySpan<WindowEvent> PollEvents();
    }
}
