using MBG.Graphics.Commands;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Rendering;
using MBG.Graphics.Resources;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Shaders;

namespace MBG.Graphics.Devices
{
    public sealed class GraphicsDevice : IDisposable
    {
        public PresentationTarget PresentationTarget { get; }

        public bool IsDisposed { get; private set; }

        internal readonly IGraphicsDeviceBackend _backend;

        private readonly HashSet<GraphicsResource> _resources = [];

        /// <summary>Takes ownership of the supplied backend.</summary>
        public GraphicsDevice(IGraphicsDeviceBackend backend)
        {
            ArgumentNullException.ThrowIfNull(backend);

            _backend = backend;
            PresentationTarget = new(this);
        }

        public Buffer<T> CreateBuffer<T>(BufferUsage usage, ReadOnlySpan<T> data) where T : unmanaged
        {
            EnsureAvailable();
            if (!Enum.IsDefined(usage)) throw new ArgumentOutOfRangeException(nameof(usage));

            return new(this, _backend.CreateBuffer(usage, data));
        }

        public bool SupportsShaderFormat(ShaderCodeFormat format)
        {
            EnsureAvailable();
            return _backend.SupportsShaderFormat(format);
        }

        public ShaderProgram CreateShaderProgram(ShaderCode vertex, ShaderCode fragment)
        {
            EnsureAvailable();
            ArgumentNullException.ThrowIfNull(vertex);
            ArgumentNullException.ThrowIfNull(fragment);

            if (!SupportsShaderFormat(vertex.Format) || !SupportsShaderFormat(fragment.Format))
                throw new NotSupportedException("The backend does not support the supplied shader format.");

            return new(this, _backend.CreateShaderProgram(vertex, fragment));
        }

        public GraphicsPipelineDescriptor CreateGraphicsPipeline()
        {
            EnsureAvailable();
            return new(this);
        }

        public CommandEncoder CreateCommandEncoder()
        {
            EnsureAvailable();
            return new(this);
        }

        public void Submit(CommandBuffer commands)
        {
            EnsureAvailable();
            ArgumentNullException.ThrowIfNull(commands);

            if (commands.Device != this) throw new ArgumentException("Command buffer belongs to another device.", nameof(commands));
        
            PresentationTarget.EnsureReadyToSubmit();
            commands.Execute(_backend.Commands);
            PresentationTarget.MarkSubmitted();
        }

        internal void Register(GraphicsResource resource) => _resources.Add(resource);
        internal void Unregister(GraphicsResource resource) => _resources.Remove(resource);

        internal void EnsureAvailable()
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);

            _backend.ValidateAccess();
        }

        public void Dispose()
        {
            if (IsDisposed) return;

            EnsureAvailable();

            foreach (var resource in _resources.OfType<GraphicsPipeline>().ToArray()) resource.Dispose();
            foreach (var resource in _resources.ToArray()) resource.Dispose();
            
            _backend.Dispose();
            
            IsDisposed = true;
        }
    }
}
