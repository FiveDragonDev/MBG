using MBG.Graphics.Commands;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Rendering;
using MBG.Graphics.Resources;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Resources.Textures;

namespace MBG.Graphics.Devices
{
    public sealed class GraphicsDevice : IDisposable
    {
        public GraphicsDeviceInformation? Information => _backend.Information;

        public PresentationTarget PresentationTarget { get; }

        public bool IsDisposed { get; private set; }

        internal readonly IGraphicsDeviceBackend _backend;

        private readonly HashSet<ResourceLifetime> _resources = [];
        private readonly HashSet<IDisposable> _work = [];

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

        /// <summary>Creates a single-level texture from tightly packed rows. Empty data allocates uninitialized storage.</summary>
        public Texture2D CreateTexture2D(int width, int height, TextureFormat format, ReadOnlySpan<byte> data = default,
            TextureFilter filter = TextureFilter.Linear, TextureAddressMode addressMode = TextureAddressMode.Repeat)
        {
            EnsureAvailable();
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
            if (!Enum.IsDefined(filter)) throw new ArgumentOutOfRangeException(nameof(filter));
            if (!Enum.IsDefined(addressMode)) throw new ArgumentOutOfRangeException(nameof(addressMode));
            int byteSize = checked(width * height * format.GetSizeInBytes());
            if (!data.IsEmpty && data.Length != byteSize)
                throw new ArgumentException("Data size must match the texture size.", nameof(data));

            return new(this, _backend.CreateTexture2D(width, height, format, data, filter, addressMode));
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

        internal void Register(ResourceLifetime resource) => _resources.Add(resource);
        internal void Unregister(ResourceLifetime resource) => _resources.Remove(resource);

        internal void RegisterWork(IDisposable work) => _work.Add(work);
        internal void UnregisterWork(IDisposable work) => _work.Remove(work);

        internal void EnsureAvailable()
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);

            _backend.ValidateAccess();
        }

        public void Dispose()
        {
            if (IsDisposed) return;

            EnsureAvailable();

            IsDisposed = true;
            Cleanup.Run([
                .. _work.ToArray().Select<IDisposable, Action>(work => work.Dispose),
                _backend.WaitIdle,
                () => Cleanup.Run(_resources.ToArray().Select<ResourceLifetime, Action>(resource => resource.ReleaseOwner)),
                _backend.Dispose,
            ]);
        }
    }
}
