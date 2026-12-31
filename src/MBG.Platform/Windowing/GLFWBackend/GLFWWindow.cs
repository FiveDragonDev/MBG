using Hexa.NET.GLFW;
using System.Runtime.InteropServices;

namespace MBG.Platform.Windowing.GLFWBackend
{
    public sealed class GLFWWindow : IWindow
    {
        /// <summary>Borrowed GLFW handle. Valid only until window disposal, on the owning thread.</summary>
        public GLFWwindowPtr Handle
        {
            get
            {
                EnsureThread();
                ObjectDisposedException.ThrowIf(_disposed, this);

                return _nativeHandle;
            }
        }

        public string Title
        {
            get => GLFW.GetWindowTitleS(Handle);
            set => GLFW.SetWindowTitle(Handle, value);
        }

        public int Width
        {
            get
            {
                int width = 0, height = 0;
                GLFW.GetWindowSize(Handle, ref width, ref height);
                return width;
            }
        }
        public int Height
        {
            get
            {
                int width = 0, height = 0;
                GLFW.GetWindowSize(Handle, ref width, ref height);
                return height;
            }
        }

        public (int Width, int Height) FramebufferSize
        {
            get
            {
                int width = 0, height = 0;
                GLFW.GetFramebufferSize(Handle, ref width, ref height);
                return (width, height);
            }
        }

        public bool IsFocused => Attr(GLFW.GLFW_FOCUSED) == GLFW.GLFW_TRUE;
        public bool IsVisible => Attr(GLFW.GLFW_VISIBLE) == GLFW.GLFW_TRUE;
        public bool IsOpen => GLFW.WindowShouldClose(Handle) == GLFW.GLFW_FALSE;

        public WindowState State
        {
            get
            {
                if (Attr(GLFW.GLFW_ICONIFIED) == GLFW.GLFW_TRUE) return WindowState.Minimized;
                if (Attr(GLFW.GLFW_MAXIMIZED) == GLFW.GLFW_TRUE) return WindowState.Maximized;
                return WindowState.Normal;
            }
            set
            {
                switch (value)
                {
                    case WindowState.Normal:
                        if (Attr(GLFW.GLFW_ICONIFIED) == GLFW.GLFW_TRUE) GLFW.RestoreWindow(Handle);
                        if (Attr(GLFW.GLFW_MAXIMIZED) == GLFW.GLFW_TRUE) GLFW.RestoreWindow(Handle);
                        break;

                    case WindowState.Minimized: GLFW.IconifyWindow(Handle); break;
                    case WindowState.Maximized: GLFW.MaximizeWindow(Handle); break;

                    default: throw new ArgumentOutOfRangeException(nameof(value));
                }
            }
        }

        public long FramebufferGeneration { get; private set; }

        private readonly GLFWwindowPtr _nativeHandle;
        private readonly int _threadId = Environment.CurrentManagedThreadId;

        private List<WindowEvent> _active = [with(16)];
        private List<WindowEvent> _staging = [with(16)];

        private readonly GLFWwindowposfun _onPos;
        private readonly GLFWwindowsizefun _onSize;
        private readonly GLFWframebuffersizefun _onFbSize;
        private readonly GLFWwindowclosefun _onClose;
        private readonly GLFWwindowfocusfun _onFocus;

        private bool _disposed;

        private void EnsureThread()
        {
            if (Environment.CurrentManagedThreadId != _threadId)
                throw new InvalidOperationException("Window operations must run on the creating thread.");
        }

        private GLFWWindow(GLFWwindowPtr handle)
        {
            _nativeHandle = handle;

            unsafe
            {
                _onPos = (w, x, y) => Enqueue(WindowEvent.Moved(x, y));
                _onSize = (w, width, height) => Enqueue(WindowEvent.WindowResized(width, height));
                _onFbSize = (w, width, height) =>
                {
                    FramebufferGeneration++;
                    Enqueue(WindowEvent.FramebufferResized(width, height));
                };
                _onClose = w => Enqueue(WindowEvent.Closed());
                _onFocus = (w, focused) => Enqueue(focused == GLFW.GLFW_TRUE ? WindowEvent.Focused() : WindowEvent.Unfocused());

                GLFW.SetWindowPosCallback(handle, _onPos);
                GLFW.SetWindowSizeCallback(handle, _onSize);
                GLFW.SetFramebufferSizeCallback(handle, _onFbSize);
                GLFW.SetWindowCloseCallback(handle, _onClose);
                GLFW.SetWindowFocusCallback(handle, _onFocus);
            }
        }

        internal static GLFWWindow Create(WindowCreateInfo info, Action? configureNativeWindow)
        {
            ArgumentNullException.ThrowIfNull(info);
            ArgumentNullException.ThrowIfNull(info.Title);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(info.Width);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(info.Height);

            if (!Enum.IsDefined(info.Mode) || !Enum.IsDefined(info.State))
                throw new ArgumentException("Unknown window mode or state.", nameof(info));

            GLFW.DefaultWindowHints();
            try
            {
                GLFW.WindowHint(GLFW.GLFW_CLIENT_API, GLFW.GLFW_NO_API);
                configureNativeWindow?.Invoke();

                GLFW.WindowHint(GLFW.GLFW_RESIZABLE, info.Resizable ? GLFW.GLFW_TRUE : GLFW.GLFW_FALSE);
                GLFW.WindowHint(GLFW.GLFW_VISIBLE, info.Visible ? GLFW.GLFW_TRUE : GLFW.GLFW_FALSE);
                GLFW.WindowHint(GLFW.GLFW_DECORATED, info.Mode == WindowMode.Borderless ? GLFW.GLFW_FALSE : GLFW.GLFW_TRUE);

                GLFWmonitorPtr monitor = GLFWmonitorPtr.Null;
                int width = info.Width, height = info.Height;

                if (info.Mode == WindowMode.Fullscreen)
                {
                    monitor = GLFW.GetPrimaryMonitor();
                    if (monitor.IsNull) throw new InvalidOperationException("No primary monitor is available.");

                    var mode = GLFW.GetVideoMode(monitor);
                    width = mode.Width;
                    height = mode.Height;
                }
                else if (info.Mode == WindowMode.Borderless)
                {
                    var mon = GLFW.GetPrimaryMonitor();
                    if (!mon.IsNull)
                    {
                        int x = 0, y = 0;
                        GLFW.GetMonitorWorkarea(mon, ref x, ref y, ref width, ref height);
                    }
                }

                var handle = GLFW.CreateWindow(width, height, info.Title, monitor, GLFWwindowPtr.Null);
                if (handle.IsNull) throw GLFWWindowSystem.NativeError("GLFW window/context creation failed");

                try
                {
                    GLFWWindow window = new(handle);

                    switch (info.State)
                    {
                        case WindowState.Maximized: GLFW.MaximizeWindow(handle); break;
                        case WindowState.Minimized: GLFW.IconifyWindow(handle); break;
                    }

                    return window;
                }
                catch
                {
                    GLFW.DestroyWindow(handle);
                    throw;
                }
            }
            finally { GLFW.DefaultWindowHints(); }
        }

        public void Close() => GLFW.SetWindowShouldClose(Handle, GLFW.GLFW_TRUE);

        public void Show() => GLFW.ShowWindow(Handle);
        public void Hide() => GLFW.HideWindow(Handle);

        public ReadOnlySpan<WindowEvent> PollEvents()
        {
            _ = Handle;
            _active.Clear();
            (_active, _staging) = (_staging, _active); // swap
            return CollectionsMarshal.AsSpan(_active);
        }

        private void Enqueue(WindowEvent evt) => _staging.Add(evt);
        private int Attr(int attrib) => GLFW.GetWindowAttrib(Handle, attrib);

        public void Dispose()
        {
            EnsureThread();
            if (_disposed) return;

            unsafe
            {
                GLFW.SetWindowPosCallback(Handle, (delegate*<GLFWwindow*, int, int, void>)null);
                GLFW.SetWindowSizeCallback(Handle, (delegate*<GLFWwindow*, int, int, void>)null);
                GLFW.SetFramebufferSizeCallback(Handle, (delegate*<GLFWwindow*, int, int, void>)null);
                GLFW.SetWindowCloseCallback(Handle, (delegate*<GLFWwindow*, void>)null);
                GLFW.SetWindowFocusCallback(Handle, (delegate*<GLFWwindow*, int, void>)null);
            }

            GLFW.DestroyWindow(Handle);

            _disposed = true;

            _active.Clear();
            _staging.Clear();
        }
    }
}
