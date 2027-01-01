using Hexa.NET.GLFW;
using MBG.Platform.Windowing;
using System.Runtime.InteropServices;

namespace MBG.Platform.Backend.GLFW.Windowing
{
    public sealed class GLFWWindow : IOpenGLWindow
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
            get => Glfw.GetWindowTitleS(Handle);
            set => Glfw.SetWindowTitle(Handle, value);
        }

        public int Width
        {
            get
            {
                int width = 0, height = 0;
                Glfw.GetWindowSize(Handle, ref width, ref height);
                return width;
            }
        }

        public int Height
        {
            get
            {
                int width = 0, height = 0;
                Glfw.GetWindowSize(Handle, ref width, ref height);
                return height;
            }
        }

        public (int Width, int Height) FramebufferSize
        {
            get
            {
                int width = 0, height = 0;
                Glfw.GetFramebufferSize(Handle, ref width, ref height);
                return (width, height);
            }
        }

        public bool IsFocused => GetAttribute(Glfw.GLFW_FOCUSED) == Glfw.GLFW_TRUE;
        public bool IsVisible => GetAttribute(Glfw.GLFW_VISIBLE) == Glfw.GLFW_TRUE;
        public bool IsOpen => Glfw.WindowShouldClose(Handle) == Glfw.GLFW_FALSE;

        public WindowState State
        {
            get
            {
                if (GetAttribute(Glfw.GLFW_ICONIFIED) == Glfw.GLFW_TRUE) return WindowState.Minimized;
                if (GetAttribute(Glfw.GLFW_MAXIMIZED) == Glfw.GLFW_TRUE) return WindowState.Maximized;
                return WindowState.Normal;
            }
            set
            {
                switch (value)
                {
                    case WindowState.Normal:
                        if (GetAttribute(Glfw.GLFW_ICONIFIED) == Glfw.GLFW_TRUE) Glfw.RestoreWindow(Handle);
                        if (GetAttribute(Glfw.GLFW_MAXIMIZED) == Glfw.GLFW_TRUE) Glfw.RestoreWindow(Handle);
                        break;

                    case WindowState.Minimized: Glfw.IconifyWindow(Handle); break;
                    case WindowState.Maximized: Glfw.MaximizeWindow(Handle); break;

                    default: throw new ArgumentOutOfRangeException(nameof(value));
                }
            }
        }

        public long FramebufferGeneration { get; private set; }

        public bool HasOpenGLContext => Glfw.GetWindowAttrib(Handle, Glfw.GLFW_CLIENT_API) == Glfw.GLFW_OPENGL_API;
        public unsafe nint GetProcAddress(string name) => (nint)Glfw.GetProcAddress(name);
        public void MakeContextCurrent() => Glfw.MakeContextCurrent(Handle);
        public void SetSwapInterval(int interval) => Glfw.SwapInterval(interval);
        public void SwapBuffers() => Glfw.SwapBuffers(Handle);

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
                _onFocusChanged = (_, focused) => Enqueue(focused == Glfw.GLFW_TRUE ? WindowEvent.Focused() : WindowEvent.Unfocused());

                Glfw.SetWindowPosCallback(handle, _onPositionChanged);
                Glfw.SetWindowSizeCallback(handle, _onSizeChanged);
                Glfw.SetFramebufferSizeCallback(handle, _onFramebufferSizeChanged);
                Glfw.SetWindowCloseCallback(handle, _onClosed);
                Glfw.SetWindowFocusCallback(handle, _onFocusChanged);
            }
        }

        internal static GLFWWindow Create(GLFWWindowSystem system, WindowCreateInfo info, OpenGLContextOptions? context, Action? configureNativeWindow)
        {
            ArgumentNullException.ThrowIfNull(info);
            ArgumentNullException.ThrowIfNull(info.Title);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(info.Width);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(info.Height);

            if (!Enum.IsDefined(info.Mode) || !Enum.IsDefined(info.State))
                throw new ArgumentException("Unknown window mode or state.", nameof(info));

            Glfw.DefaultWindowHints();
            try
            {
                if (context is null) Glfw.WindowHint(Glfw.GLFW_CLIENT_API, Glfw.GLFW_NO_API);
                else
                {
                    Glfw.WindowHint(Glfw.GLFW_CLIENT_API, Glfw.GLFW_OPENGL_API);
                    Glfw.WindowHint(Glfw.GLFW_CONTEXT_VERSION_MAJOR, context.RequestedVersion.Major);
                    Glfw.WindowHint(Glfw.GLFW_CONTEXT_VERSION_MINOR, context.RequestedVersion.Minor);
                    Glfw.WindowHint(Glfw.GLFW_OPENGL_PROFILE, context.Profile == OpenGLContextProfile.Core ?
                        Glfw.GLFW_OPENGL_CORE_PROFILE : Glfw.GLFW_OPENGL_COMPAT_PROFILE);
                    Glfw.WindowHint(Glfw.GLFW_OPENGL_DEBUG_CONTEXT, context.DebugContext ? 1 : 0);
                    Glfw.WindowHint(Glfw.GLFW_OPENGL_FORWARD_COMPAT, context.ForwardCompatible ? 1 : 0);
                    Glfw.WindowHint(Glfw.GLFW_DEPTH_BITS, context.DepthBits);
                    Glfw.WindowHint(Glfw.GLFW_STENCIL_BITS, context.StencilBits);
                    Glfw.WindowHint(Glfw.GLFW_SRGB_CAPABLE, context.SrgbCapable ? 1 : 0);
                    Glfw.WindowHint(Glfw.GLFW_SAMPLES, context.Samples);
                }
                configureNativeWindow?.Invoke();

                Glfw.WindowHint(Glfw.GLFW_RESIZABLE, info.Resizable ? Glfw.GLFW_TRUE : Glfw.GLFW_FALSE);
                Glfw.WindowHint(Glfw.GLFW_VISIBLE, info.Visible ? Glfw.GLFW_TRUE : Glfw.GLFW_FALSE);
                Glfw.WindowHint(Glfw.GLFW_DECORATED, info.Mode == WindowMode.Borderless ? Glfw.GLFW_FALSE : Glfw.GLFW_TRUE);

                GLFWmonitorPtr monitor = GLFWmonitorPtr.Null;
                int width = info.Width, height = info.Height;

                if (info.Mode == WindowMode.Fullscreen)
                {
                    monitor = Glfw.GetPrimaryMonitor();
                    if (monitor.IsNull) throw new InvalidOperationException("No primary monitor is available.");

                    var mode = Glfw.GetVideoMode(monitor);
                    width = mode.Width;
                    height = mode.Height;
                }
                else if (info.Mode == WindowMode.Borderless)
                {
                    var primaryMonitor = Glfw.GetPrimaryMonitor();
                    if (!primaryMonitor.IsNull)
                    {
                        int x = 0, y = 0;
                        Glfw.GetMonitorWorkarea(primaryMonitor, ref x, ref y, ref width, ref height);
                    }
                }

                var handle = Glfw.CreateWindow(width, height, info.Title, monitor, GLFWwindowPtr.Null);
                if (handle.IsNull) throw GLFWWindowSystem.CreateNativeError("GLFW window/context creation failed");

                try
                {
                    GLFWWindow window = new(system, handle);

                    switch (info.State)
                    {
                        case WindowState.Maximized: Glfw.MaximizeWindow(handle); break;
                        case WindowState.Minimized: Glfw.IconifyWindow(handle); break;
                    }

                    return window;
                }
                catch
                {
                    Glfw.DestroyWindow(handle);
                    throw;
                }
            }
            finally { Glfw.DefaultWindowHints(); }
        }

        public void Close() => Glfw.SetWindowShouldClose(Handle, Glfw.GLFW_TRUE);
        public void Show() => Glfw.ShowWindow(Handle);
        public void Hide() => Glfw.HideWindow(Handle);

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
            try { Glfw.DestroyWindow(_nativeHandle); }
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
        private int GetAttribute(int attribute) => Glfw.GetWindowAttrib(Handle, attribute);

        private void EnsureThread()
        {
            if (Environment.CurrentManagedThreadId != _threadId)
                throw new InvalidOperationException("Window operations must run on the creating thread.");
        }
    }
}
