using MBG.Graphics.Commands;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Rendering;
using MBG.Graphics.Resources;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Resources.Textures;
using Cleanup = MBG.Graphics.Resources.ResourceLifetime.Cleanup;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Graphics.Devices
{
    public sealed class GraphicsDevice : IDisposable
    {
        public GraphicsDeviceInformation? Information => _backend.Information;

        public bool IsDisposed { get; private set; }

        internal readonly IGraphicsDeviceBackend _backend;

        private readonly HashSet<ResourceLifetime> _resources = [];
        private readonly HashSet<IDisposable> _work = [];

        /// <summary>Takes ownership of the supplied backend.</summary>
        public GraphicsDevice(IGraphicsDeviceBackend backend)
        {
            ArgumentNullException.ThrowIfNull(backend);

            _backend = backend;
        }

        public Buffer<T> CreateBuffer<T>(BufferUsage usage, ReadOnlySpan<T> initialData,
            BufferUpdateHint updateHint = BufferUpdateHint.Static) where T : unmanaged
        {
            int byteSize = ValidateBuffer<T>(usage, initialData.Length, updateHint);
            return new(this, _backend.CreateBuffer(usage, byteSize, MemoryMarshal.AsBytes(initialData), updateHint));
        }

        /// <summary>Allocates fixed capacity with undefined contents. Zero capacity is allowed.</summary>
        public Buffer<T> CreateBuffer<T>(BufferUsage usage, int elementCount,
            BufferUpdateHint updateHint = BufferUpdateHint.Static) where T : unmanaged
        {
            int byteSize = ValidateBuffer<T>(usage, elementCount, updateHint);
            return new(this, _backend.CreateBuffer(usage, byteSize, default, updateHint));
        }

        private int ValidateBuffer<T>(BufferUsage usage, int elementCount, BufferUpdateHint updateHint) where T : unmanaged
        {
            EnsureAvailable();
            ArgumentOutOfRangeException.ThrowIfNegative(elementCount);
            if (!Enum.IsDefined(usage)) throw new ArgumentOutOfRangeException(nameof(usage));
            if (!Enum.IsDefined(updateHint)) throw new ArgumentOutOfRangeException(nameof(updateHint));

            return checked(elementCount * Unsafe.SizeOf<T>());
        }

        public Sampler CreateSampler(SamplerDescription? description = null)
        {
            EnsureAvailable();
            description ??= new();
            description.Validate();
            RequireFeature(GraphicsFeatures.Samplers);
            return new(this, _backend.CreateSampler(description), description);
        }

        /// <summary>Creates a single-level texture from tightly packed rows. Empty data allocates uninitialized storage.</summary>
        public Texture2D CreateTexture2D(int width, int height, TextureFormat format, ReadOnlySpan<byte> data = default) =>
            CreateTexture2D(new(width, height, format), data);

        public Texture2D CreateTexture2D(Texture2DDescription description, ReadOnlySpan<byte> data = default)
        {
            EnsureAvailable();
            ArgumentNullException.ThrowIfNull(description);

            var (width, height, format) = description;
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

            if (Information is { } info && (width > info.MaxTextureSize || height > info.MaxTextureSize))
                throw new ArgumentException("Texture size exceeds the device limit.", nameof(description));
            int byteSize = checked(width * height * format.GetSizeInBytes());
            if (!data.IsEmpty && data.Length != byteSize)
                throw new ArgumentException("Data size must match the texture size.", nameof(data));

            if (description.Usage == 0 || (description.Usage & ~(TextureUsage.Sampled | TextureUsage.RenderTarget)) != 0)
                throw new ArgumentOutOfRangeException(nameof(description));

            RequireFeature(GraphicsFeatures.Textures2D);
            return new(this, _backend.CreateTexture2D(description, data), description.Usage);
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

        public GraphicsPipelineBuilder CreateGraphicsPipeline()
        {
            EnsureAvailable();
            return new(this);
        }

        public CommandEncoder CreateCommandEncoder()
        {
            EnsureAvailable();
            return new(this);
        }

        public GraphicsPipeline CreateGraphicsPipeline(GraphicsPipelineDescription description)
        {
            EnsureAvailable();
            ArgumentNullException.ThrowIfNull(description);
            description.Validate(Information);

            if (description.Shader is { } borrowed && borrowed.Device != this)
                throw new ArgumentException("Shader belongs to another device.", nameof(description));

            var shader = description.Shader ?? CreateShaderProgram(description.VertexShader!, description.FragmentShader!);

            IGraphicsPipelineBackend? backend = null;
            GraphicsPipeline pipeline;
            try
            {
                shader.EnsureAvailable();
                backend = _backend.CreatePipeline(description, shader._backend);
                pipeline = new(this, description, shader, backend);
            }
            catch (Exception creationError)
            {
                try
                {
                    Cleanup.Run([
                        () => backend?.Dispose(),
                        () => { if (description.Shader is null) shader.Dispose(); }
                    ]);
                }
                catch (Exception cleanupError) { throw new AggregateException(creationError, cleanupError); }
                throw;
            }

            if (description.Shader is null) shader.Dispose();
            return pipeline;
        }

        public void Submit(CommandBuffer commands)
        {
            EnsureAvailable();
            ArgumentNullException.ThrowIfNull(commands);

            if (commands.Device != this) throw new ArgumentException("Command buffer belongs to another device.", nameof(commands));

            commands.Execute(_backend.Commands);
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

        internal void RequireFeature(GraphicsFeatures feature)
        {
            if (Information is { } info && (info.ImplementedFeatures & feature) != feature)
                throw new NotSupportedException($"The device does not support {feature}.");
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
