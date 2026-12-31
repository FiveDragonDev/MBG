using MBG.Graphics.Devices;
using MBG.Graphics.Resources;

namespace MBG.Graphics.Commands
{
    public sealed class CommandBuffer : IDisposable
    {
        internal GraphicsDevice Device { get; }

        private Action<IRenderCommandBackend>[] _commands;
        private ResourceLifetime[] _resources;
        private bool _terminal;

        internal CommandBuffer(GraphicsDevice device, Action<IRenderCommandBackend>[] commands, ResourceLifetime[] resources)
        {
            Device = device;
            device.RegisterWork(this);

            _commands = commands;
            _resources = resources;
        }

        internal void Execute(IRenderCommandBackend backend)
        {
            if (_terminal) throw new InvalidOperationException("A command buffer can only be submitted once and must not be disposed.");
            _terminal = true;

            var resources = _resources;
            _resources = [];

            Device.UnregisterWork(this);
            Exception? executionError = null;
            try
            {
                foreach (var command in _commands) command(backend);
            }
            catch (Exception error) { executionError = error; }
            finally { _commands = []; }

            if (executionError is not null)
            {
                try { Retire(); }
                catch (Exception retirementError) { throw new AggregateException(executionError, retirementError); }

                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(executionError).Throw();
            }
            else Retire();

            void Retire() => Device._backend.RetireSubmission(() => Cleanup.Run(resources.Select<ResourceLifetime, Action>(r => r.Release)));
        }

        public void Dispose()
        {
            if (_terminal) return;
            if (!Device.IsDisposed) Device.EnsureAvailable();
            _terminal = true;

            var resources = _resources;
            _resources = [];
            _commands = [];
            Device.UnregisterWork(this);

            Cleanup.Run(resources.Select<ResourceLifetime, Action>(r => r.Release));
        }
    }
}
