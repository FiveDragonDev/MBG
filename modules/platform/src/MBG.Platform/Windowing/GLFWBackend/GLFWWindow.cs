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
                ObjectDisposedException.ThrowIf(_isDisposed, this);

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

        public bool IsFocused => GetAttribute(GLFW.GLFW_FOCUSED) == GLFW.GLFW_TRUE;
        public bool IsVisible => GetAttribute(GLFW.GLFW_VISIBLE) == GLFW.GLFW_TRUE;
        public bool IsOpen => GLFW.WindowShouldClose(Handle) == GLFW.GLFW_FALSE;

        public WindowState State
        {
            get
            {
                if (GetAttribute(GLFW.GLFW_ICONIFIED) == GLFW.GLFW_TRUE) return WindowState.Minimized;
                if (GetAttribute(GLFW.GLFW_MAXIMIZED) == GLFW.GLFW_TRUE) return WindowState.Maximized;
                return WindowState.Normal;
            }
            set
            {
                switch (value)
                {
                    case WindowState.Normal:
                        if (GetAttribute(GLFW.GLFW_ICONIFIED) == GLFW.GLFW_TRUE) GLFW.RestoreWindow(Handle);
                        if (GetAttribute(GLFW.GLFW_MAXIMIZED) == GLFW.GLFW_TRUE) GLFW.RestoreWindow(Handle);
                        break;

                    case WindowState.Minimized: GLFW.IconifyWindow(Handle); break;
                    case WindowState.Maximized: GLFW.MaximizeWindow(Handle); break;

                    default: throw new ArgumentOutOfRangeException(nameof(value));
                }
            }
        }

        public long FramebufferGeneration { get; private set; }

        private readonly GLFWwindowPtr _nativeHandle;
        private readonly GLFWWindowSystem _system;
        private readonly int _threadId = Environment.CurrentManagedThreadId;

        private readonly GLFWwindowposfun _onPositionChanged;
        private readonly GLFWwindowsizefun _onSizeChanged;
        private readonly GLFWframebuffersizefun _onFramebufferSizeChanged;
        private readonly GLFWwindowclosefun _onClosed;
        private readonly GLFWwindowfocusfun _onFocusChanged;

        private List<WindowEvent> _activeEvents = [with(16)];
        private List<WindowEvent> _pendingEvents = [with(16)];
        private bool _isDisposed;

        private GLFWWindow(GLFWWindowSystem system, GLFWwindowPtr handle)
        {
            _system = system;
            _nativeHandle = handle;

            unsafe
            {
                _onPositionChanged = (_, x, y) => Enqueue(WindowEvent.Moved(x, y));
                _onSizeChanged = (_, width, height) => Enqueue(WindowEvent.WindowResized(width, height));
                _onFramebufferSizeChanged = (_, width, height) =>
                {
                    FramebufferGeneration++;
                    Enqueue(WindowEvent.FramebufferResized(width, height));
                };
                _onClosed = _ => Enqueue(WindowEvent.Closed());
                _onFocusChanged = (_, focused) => Enqueue(focused == GLFW.GLFW_TRUE ? WindowEvent.Focused() : WindowEvent.Unfocused());

                GLFW.SetWindowPosCallback(handle, _onPositionChanged);
                GLFW.SetWindowSizeCallback(handle, _onSizeChanged);
                GLFW.SetFramebufferSizeCallback(handle, _onFramebufferSizeChanged);
                GLFW.SetWindowCloseCallback(handle, _onClosed);
                GLFW.SetWindowFocusCallback(handle, _onFocusChanged);
            }
        }

        internal static GLFWWindow Create(GLFWWindowSystem system, WindowCreateInfo info, Action? configureNativeWindow)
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
                    var primaryMonitor = GLFW.GetPrimaryMonitor();
                    if (!primaryMonitor.IsNull)
                    {
                        int x = 0, y = 0;
                        GLFW.GetMonitorWorkarea(primaryMonitor, ref x, ref y, ref width, ref height);
                    }
                }

                var handle = GLFW.CreateWindow(width, height, info.Title, monitor, GLFWwindowPtr.Null);
                if (handle.IsNull) throw GLFWWindowSystem.CreateNativeError("GLFW window/context creation failed");

                try
                {
                    GLFWWindow window = new(system, handle);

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
            _activeEvents.Clear();
            (_activeEvents, _pendingEvents) = (_pendingEvents, _activeEvents);
            return CollectionsMarshal.AsSpan(_activeEvents);
        }

        public void Dispose()
        {
            EnsureThread();
            if (_isDisposed) return;

            // DestroyWindow removes callbacks too. Keep their delegates rooted through native teardown.
            // Detach the managed owner even if the native binding reports a cleanup failure.
            try { GLFW.DestroyWindow(_nativeHandle); }
            finally
            {
                _isDisposed = true;
                _system.Unregister(this);
                _activeEvents.Clear();
                _pendingEvents.Clear();
                GC.KeepAlive(this);
            }
        }

        private void Enqueue(WindowEvent evt) => _pendingEvents.Add(evt);
        private int GetAttribute(int attribute) => GLFW.GetWindowAttrib(Handle, attribute);

        private void EnsureThread()
        {
            if (Environment.CurrentManagedThreadId != _threadId)
                throw new InvalidOperationException("Window operations must run on the creating thread.");
        }
    }
}
