namespace MBG.Platform.Windowing
{
    public enum WindowEventType : byte
    {
        Moved,

        WindowResized,
        FramebufferResized,

        CloseRequested,

        FocusGained,
        FocusLost,
    }

    public readonly struct WindowEvent
    {
        public (int X, int Y) Vec2 => Type is WindowEventType.Moved or
            WindowEventType.WindowResized or
            WindowEventType.FramebufferResized ?
            (unchecked((int)(_payload >> 32)), unchecked((int)_payload)) :
            throw new InvalidOperationException($"Event {Type} has no Vec2 payload.");

        public readonly WindowEventType Type;

        private readonly ulong _payload;

        private WindowEvent(WindowEventType type, ulong payload)
        {
            Type = type;
            _payload = payload;
        }
        private WindowEvent(WindowEventType type) : this(type, 0) { }
        private WindowEvent(WindowEventType type, int x, int y) : this(type, (unchecked((ulong)x) << 32) | unchecked((uint)y)) { }

        public static WindowEvent Moved(int x, int y) => new(WindowEventType.Moved, x, y);
        
        public static WindowEvent WindowResized(int x, int y) => new(WindowEventType.WindowResized, x, y);
        public static WindowEvent FramebufferResized(int x, int y) => new(WindowEventType.FramebufferResized, x, y);
        
        public static WindowEvent Closed() => new(WindowEventType.CloseRequested);

        public static WindowEvent Focused() => new(WindowEventType.FocusGained);
        public static WindowEvent Unfocused() => new(WindowEventType.FocusLost);
    }
}
