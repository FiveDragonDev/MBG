using System.Runtime.CompilerServices;
using MBG.Graphics.Devices;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Rendering;
using MBG.Graphics.Resources;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Textures;

namespace MBG.Graphics.Commands
{
    public sealed class CommandEncoder : IDisposable
    {
        private readonly List<Action<IRenderCommandBackend>> _commands = [];
        private readonly HashSet<ResourceLifetime> _resources = [];

        private readonly GraphicsDevice _device;

        private bool _inPass, _hasPass, _finished;

        private GraphicsPipeline? _pipeline;
        private IBufferBackend? _vertices, _indices;
        private int _vertexSize;

        private IndexFormat _indexFormat;

        internal CommandEncoder(GraphicsDevice device)
        {
            _device = device;
            device.RegisterWork(this);
        }

        public void BeginRenderPass(PresentationTarget target)
        {
            EnsureRecording();
            ArgumentNullException.ThrowIfNull(target);

            if (_hasPass) throw new InvalidOperationException("Only one presentation pass per encoder is supported.");
            if (target.Device != _device) throw new ArgumentException("Target belongs to another device.");

            int width = target.Width, height = target.Height;
            if (width <= 0 || height <= 0) throw new InvalidOperationException("Set the target framebuffer size before recording.");
            
            _commands.Add(backend => backend.BeginFrame(width, height));
            _inPass = _hasPass = true;
        }

        public void SetPipeline(GraphicsPipeline pipeline)
        {
            EnsurePass();
            Track(pipeline);
            _pipeline = pipeline;
        }

        public void SetVertexBuffer<T>(int slot, Buffer<T> buffer) where T : unmanaged
        {
            EnsurePass();
            if (slot != 0) throw new ArgumentOutOfRangeException(nameof(slot), "Only vertex buffer slot 0 is supported.");
            ArgumentNullException.ThrowIfNull(buffer);
            
            if (buffer.Usage != BufferUsage.Vertex) throw new ArgumentException("A vertex buffer is required.");

            Track(buffer);
            _vertices = buffer._backend;
            _vertexSize = Unsafe.SizeOf<T>();
        }

        public void SetIndexBuffer<T>(Buffer<T> buffer) where T : unmanaged
        {
            EnsurePass();
            ArgumentNullException.ThrowIfNull(buffer);
            if (buffer.Usage != BufferUsage.Index) throw new ArgumentException("An index buffer is required.");
            if (typeof(T) != typeof(ushort) && typeof(T) != typeof(uint))
                throw new ArgumentException("Index elements must be ushort or uint.");

            Track(buffer);
            _indices = buffer._backend;
            _indexFormat = typeof(T) == typeof(ushort) ? IndexFormat.UInt16 : IndexFormat.UInt32;
        }

        /// <summary>Binds a texture for subsequent draws; null clears the slot.</summary>
        public void SetTexture(int slot, Texture2D? texture)
        {
            EnsurePass();
            ArgumentOutOfRangeException.ThrowIfNegative(slot);
            if (texture is not null) Track(texture);
            var resource = texture?._backend;
            _commands.Add(backend => backend.SetTexture(slot, resource));
        }

        public void Clear(float red, float green, float blue, float alpha = 1)
        {
            EnsurePass();
            _commands.Add(backend => backend.Clear(red, green, blue, alpha));
        }

        public void SetViewport(int x, int y, int width, int height)
        {
            EnsurePass();
            ArgumentOutOfRangeException.ThrowIfNegative(width);
            ArgumentOutOfRangeException.ThrowIfNegative(height);

            _commands.Add(backend => backend.SetViewport(x, y, width, height));
        }

        public void DrawIndexed(int indexCount, int indexOffset = 0)
        {
            EnsurePass();
            if (_pipeline is null || _vertices is null || _indices is null)
                throw new InvalidOperationException("Bind a pipeline, vertex buffer and index buffer before drawing.");

            if (_pipeline.VertexLayout.StrideInBytes != _vertexSize)
                throw new ArgumentException("Vertex buffer element size does not match the layout stride.");
            
            if (_pipeline.VertexLayout.InstanceDivisor != 0)
                throw new NotSupportedException("DrawIndexed requires a per-vertex layout.");
            
            ArgumentOutOfRangeException.ThrowIfNegative(indexCount);
            ArgumentOutOfRangeException.ThrowIfNegative(indexOffset);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(indexOffset, _indices.ElementCount - indexCount);

            var pipeline = _pipeline.Backend;
            var vertices = _vertices;
            var indices = _indices;
            var format = _indexFormat;
            
            _commands.Add(backend => backend.DrawIndexed(pipeline, vertices, indices, indexCount, indexOffset, format));
        }

        public void EndRenderPass()
        {
            EnsurePass();
            _commands.Add(backend => backend.EndFrame());
            _inPass = false;
        }

        public CommandBuffer Finish()
        {
            EnsureRecording();
            if (_inPass || !_hasPass) throw new InvalidOperationException("Record and end a render pass before finishing.");
            var result = new CommandBuffer(_device, [.. _commands], [.. _resources]);
            _resources.Clear(); // Transfer, not another retention.
            Close();
            return result;
        }

        private void Close()
        {
            _finished = true;
            _commands.Clear();
            _pipeline = null;
            _vertices = _indices = null;
            _device.UnregisterWork(this);
        }

        public void Dispose()
        {
            if (_finished) return;
            if (!_device.IsDisposed) _device.EnsureAvailable();
            var resources = _resources.ToArray();
            _resources.Clear();
            Close();
            Cleanup.Run(resources.Select<ResourceLifetime, Action>(r => r.Release));
        }

        private void EnsureRecording()
        {
            _device.EnsureAvailable();
            if (_finished) throw new InvalidOperationException("The encoder is already finished.");
        }
        private void EnsurePass()
        {
            EnsureRecording();
            if (!_inPass) throw new InvalidOperationException("Begin a render pass first.");
        }

        private void Track(GraphicsResource resource)
        {
            ArgumentNullException.ThrowIfNull(resource);
            if (resource.Device != _device) throw new ArgumentException("Resource belongs to another device.");
            resource.EnsureAvailable();
            if (_resources.Add(resource.Lifetime)) resource.Lifetime.Retain();
        }
    }
}
