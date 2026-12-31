using MBG.Graphics.Devices;

namespace MBG.Graphics.Commands
{
    public sealed class CommandBuffer : IDisposable
    {
        internal GraphicsDevice Device { get; }

        private CommandStorage? _storage;
        private bool _terminal;

        internal CommandBuffer(GraphicsDevice device, CommandStorage storage)
        {
            Device = device;
            device.RegisterWork(this);

            _storage = storage;
        }

        internal void Execute(IRenderCommandBackend backend)
        {
            if (_terminal) throw new InvalidOperationException("A command buffer can only be submitted once and must not be disposed.");
            _storage!.ValidatePresentation();
            _terminal = true;

            var storage = _storage!;
            _storage = null;

            Device.UnregisterWork(this);
            Exception? executionError = null;
            try
            {
                storage.Execute(backend);
            }
            catch (Exception error)
            {
                executionError = error;
                try { backend.AbortSubmission(); }
                catch (Exception abortError) { executionError = new AggregateException(error, abortError); }
            }
            finally { storage.ReturnCommands(); }

            if (executionError is not null)
            {
                try { Device._backend.RetireSubmission(storage.ReleaseResources); }
                catch (Exception retirementError) { throw new AggregateException(executionError, retirementError); }

                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(executionError).Throw();
            }
            else Device._backend.RetireSubmission(storage.ReleaseResources);
        }

        public void Dispose()
        {
            if (_terminal) return;
            if (!Device.IsDisposed) Device.EnsureAvailable();
            _terminal = true;

            var storage = _storage!;
            _storage = null;
            Device.UnregisterWork(this);

            storage.Cancel();
        }
    }
}
