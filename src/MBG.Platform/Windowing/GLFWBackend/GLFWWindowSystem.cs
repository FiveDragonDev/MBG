using Hexa.NET.GLFW;

namespace MBG.Platform.Windowing.GLFWBackend
{
    public sealed class GLFWWindowSystem : IWindowSystem
    {
        private readonly Action? _configureNativeWindow;

        private readonly List<GLFWWindow> _windows = [];

        private static readonly Lock _lifetimeLock = new();
        private static int _ownerThread;
        private static int _instances;

        private bool _isDisposed;

        /// <param name="configureNativeWindow">Optional native hints, applied after defaults and before each window is created.</param>
        public GLFWWindowSystem(Action? configureNativeWindow = null)
        {
            _configureNativeWindow = configureNativeWindow;

            lock (_lifetimeLock)
            {
                if (_instances > 0 && _ownerThread != Environment.CurrentManagedThreadId)
                    throw new InvalidOperationException("All GLFW window systems must use the same thread.");

                if (_instances == 0)
                {
                    if (GLFW.Init() == 0) throw CreateNativeError("GLFW initialization failed");
                    _ownerThread = Environment.CurrentManagedThreadId;
                }

                _instances++;
            }
        }

        public IWindow CreateWindow(WindowCreateInfo info)
        {
            EnsureAvailable();

            var window = GLFWWindow.Create(this, info, _configureNativeWindow);
            _windows.Add(window);
            return window;
        }

        public void ProcessEvents()
        {
            EnsureAvailable();
            GLFW.PollEvents();
        }

        public void WaitEvents()
        {
            EnsureAvailable();
            GLFW.WaitEvents();
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            EnsureAvailable();

            _isDisposed = true;
            List<Exception> errors = [];
            foreach (var window in _windows.ToArray())
            {
                try { window.Dispose(); }
                catch (Exception error) { errors.Add(error); }
            }
            _windows.Clear();

            lock (_lifetimeLock)
            {
                if (--_instances == 0)
                {
                    try { GLFW.Terminate(); }
                    catch (Exception error) { errors.Add(error); }
                }
            }

            if (errors.Count != 0) throw new AggregateException(errors);
        }

        internal void Unregister(GLFWWindow window) => _windows.Remove(window);

        internal static unsafe InvalidOperationException CreateNativeError(string operation)
        {
            byte* description = null;
            int code = GLFW.GetError(&description);
            return new($"{operation}: GLFW 0x{code:X}: {System.Runtime.InteropServices.Marshal.PtrToStringUTF8((nint)description) ?? "No error description"}");
        }

        private void EnsureAvailable()
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            if (_ownerThread != Environment.CurrentManagedThreadId)
                throw new InvalidOperationException("Window system operations must run on the creating thread.");
        }
    }
}
