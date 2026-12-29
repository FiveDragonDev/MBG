using MBG.Graphics.Devices;
using MBG.Graphics.Resources;

namespace MBG.Graphics.Commands
{
    public sealed class CommandBuffer
    {
        internal GraphicsDevice Device { get; }

        private readonly Action<IRenderCommandBackend>[] _commands;
        private readonly GraphicsResource[] _resources;

        private bool _submitted;

        internal CommandBuffer(GraphicsDevice device, Action<IRenderCommandBackend>[] commands, GraphicsResource[] resources)
        {
            Device = device;

            _commands = commands;
            _resources = resources;
        }

        internal void Execute(IRenderCommandBackend backend)
        {
            if (_submitted) throw new InvalidOperationException("A command buffer can only be submitted once.");

            foreach (var resource in _resources) resource.EnsureAvailable();

            _submitted = true;
            
            foreach (var command in _commands) command(backend);
        }
    }
}
