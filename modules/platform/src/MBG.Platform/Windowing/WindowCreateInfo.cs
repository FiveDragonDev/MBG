namespace MBG.Platform.Windowing
{
    public enum WindowMode : byte { Windowed, Borderless, Fullscreen }

    public enum WindowState : byte { Normal, Minimized, Maximized }

    public sealed class WindowCreateInfo
    {
        public required string Title { get; init; }

        public required int Width { get; init; }
        public required int Height { get; init; }

        public bool Resizable { get; init; } = true;
        public bool Visible { get; init; } = true;

        public WindowMode Mode { get; init; } = WindowMode.Windowed;
        public WindowState State { get; init; } = WindowState.Normal;
    }
}
