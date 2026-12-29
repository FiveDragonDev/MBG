using Hexa.NET.GLFW;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace MBG.Platform.Windows.GLFWBackend
{
    public sealed class GLFWWindow : IWindow
    {
        public string Title
        {
            get => GLFW.GetWindowTitleS(_handle);
            set => GLFW.SetWindowTitle(_handle, value);
        }

        public int Width
        {
            get
            {
                int width = 0, height = 0;
                GLFW.GetWindowSize(_handle, ref width, ref height);
                return width;
            }
        }
        public int Height
        {
            get
            {
                int width = 0, height = 0;
                GLFW.GetWindowSize(_handle, ref width, ref height);
                return height;
            }
        }

        public int FramebufferWidth
        {
            get
            {
                int width = 0, height = 0;
                GLFW.GetFramebufferSize(_handle, ref width, ref height);
                return width;
            }
        }
        public int FramebufferHeight
        {
            get
            {
                int width = 0, height = 0;
                GLFW.GetFramebufferSize(_handle, ref width, ref height);
                return height;
            }
        }

        public bool IsFocused => Attr(GLFW.GLFW_FOCUSED) == GLFW.GLFW_TRUE;
        public bool IsVisible => Attr(GLFW.GLFW_VISIBLE) == GLFW.GLFW_TRUE;
        public bool IsOpen => GLFW.WindowShouldClose(_handle) == GLFW.GLFW_FALSE;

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
                        if (Attr(GLFW.GLFW_ICONIFIED) == GLFW.GLFW_TRUE)
                            GLFW.RestoreWindow(_handle);
                        if (Attr(GLFW.GLFW_MAXIMIZED) == GLFW.GLFW_TRUE)
                            GLFW.RestoreWindow(_handle);
                        break;
                    case WindowState.Minimized:
                        GLFW.IconifyWindow(_handle);
                        break;
                    case WindowState.Maximized:
                        GLFW.MaximizeWindow(_handle);
                        break;
                }
            }
        }

        private List<WindowEvent> _active = [with(16)];
        private List<WindowEvent> _staging = [with(16)];

        private readonly GLFWwindowposfun _onPos;
        private readonly GLFWwindowsizefun _onSize;
        private readonly GLFWframebuffersizefun _onFbSize;
        private readonly GLFWwindowclosefun _onClose;
        private readonly GLFWwindowfocusfun _onFocus;

        private readonly ConcurrentQueue<WindowEvent> _events = [];

        private readonly GLFWwindowPtr _handle;

        private GLFWWindow(GLFWwindowPtr handle)
        {
            _handle = handle;

            unsafe
            {
                _onPos = (w, x, y) => Enqueue(WindowEvent.Moved(x, y));
                _onSize = (w, width, height) => Enqueue(WindowEvent.WindowResized(width, height));
                _onFbSize = (w, width, height) => Enqueue(WindowEvent.FramebufferResized(width, height));
                _onClose = w => Enqueue(WindowEvent.Closed());
                _onFocus = (w, focused) => Enqueue(focused == GLFW.GLFW_TRUE ? WindowEvent.Focused() : WindowEvent.Unfocused());

                GLFW.SetWindowPosCallback(handle, _onPos);
                GLFW.SetWindowSizeCallback(handle, _onSize);
                GLFW.SetFramebufferSizeCallback(handle, _onFbSize);
                GLFW.SetWindowCloseCallback(handle, _onClose);
                GLFW.SetWindowFocusCallback(handle, _onFocus);
            }
        }

        public static IWindow Create(WindowCreateInfo info)
        {
            GLFW.WindowHint(GLFW.GLFW_CONTEXT_VERSION_MAJOR, 3);
            GLFW.WindowHint(GLFW.GLFW_CONTEXT_VERSION_MINOR, 3);
            GLFW.WindowHint(GLFW.GLFW_OPENGL_PROFILE, GLFW.GLFW_OPENGL_CORE_PROFILE);

            GLFW.WindowHint(GLFW.GLFW_RESIZABLE, info.Resizable ? GLFW.GLFW_TRUE : GLFW.GLFW_FALSE);
            GLFW.WindowHint(GLFW.GLFW_VISIBLE, info.Visible ? GLFW.GLFW_TRUE : GLFW.GLFW_FALSE);
            GLFW.WindowHint(GLFW.GLFW_DECORATED, info.Mode == WindowMode.Borderless ? GLFW.GLFW_FALSE : GLFW.GLFW_TRUE);

            GLFWmonitorPtr monitor = GLFWmonitorPtr.Null;
            int width = info.Width, height = info.Height;

            if (info.Mode == WindowMode.Fullscreen)
            {
                monitor = GLFW.GetPrimaryMonitor();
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
            if (handle.IsNull) throw new Exception("Window creation failed.");

            GLFWWindow window = new(handle);

            switch (info.State)
            {
                case WindowState.Maximized: GLFW.MaximizeWindow(handle); break;
                case WindowState.Minimized: GLFW.IconifyWindow(handle); break;
            }

            return window;
        }

        public void Close() => GLFW.SetWindowShouldClose(_handle, GLFW.GLFW_TRUE);

        public void Show() => GLFW.ShowWindow(_handle);
        public void Hide() => GLFW.HideWindow(_handle);

        public ReadOnlySpan<WindowEvent> PollEvents()
        {
            _active.Clear();
            (_active, _staging) = (_staging, _active); // swap
            return CollectionsMarshal.AsSpan(_active);
        }

        private void Enqueue(WindowEvent evt) => _staging.Add(evt);
        private int Attr(int attrib) => GLFW.GetWindowAttrib(_handle, attrib);

        public void Dispose()
        {
            unsafe
            {
                GLFW.SetWindowPosCallback(_handle, (delegate*<GLFWwindow*, int, int, void>)null);
                GLFW.SetWindowSizeCallback(_handle, (delegate*<GLFWwindow*, int, int, void>)null);
                GLFW.SetFramebufferSizeCallback(_handle, (delegate*<GLFWwindow*, int, int, void>)null);
                GLFW.SetWindowCloseCallback(_handle, (delegate*<GLFWwindow*, void>)null);
                GLFW.SetWindowFocusCallback(_handle, (delegate*<GLFWwindow*, int, void>)null);
            }

            GLFW.DestroyWindow(_handle);
        }
    }
}
