using MBG.Graphics.Devices;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Rendering;
using MBG.Graphics.Resources;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Textures;
using MBG.Graphics.Resources.Vertices;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Graphics.Commands
{
    public sealed class CommandEncoder : IDisposable
    {
        private readonly GraphicsDevice _device;

        private CommandStorage? _storage = new();
        private readonly Dictionary<ResourceLifetime, int> _resources = [];
        private readonly HashSet<int> _textureSlots = [];
        private readonly HashSet<int> _uniformSlots = [];
        private bool _isInPass, _isFinished;
        private RenderPassDescription? _pass;
        private VertexLayout? _layout;
        private PipelineLayout? _bindings;
        private IBufferBackend? _indexBuffer;
        private int _pipeline = -1, _vertices = -1, _indices = -1;
        private int _vertexSize;
        private IndexFormat _indexFormat;

        internal CommandEncoder(GraphicsDevice device)
        {
            _device = device;
            device.RegisterWork(this);
        }

        public void BeginRenderPass(PresentationTarget target) => BeginRenderPass(new RenderPassDescription(target));

        public void BeginRenderPass(RenderPassDescription description)
        {
            EnsureRecording();
            ArgumentNullException.ThrowIfNull(description);

            if (_isInPass) throw new InvalidOperationException("Nested render passes are forbidden.");
            if (!Enum.IsDefined(description.ColorLoad) || !Enum.IsDefined(description.ColorStore) ||
                !Enum.IsDefined(description.DepthLoad) || !Enum.IsDefined(description.DepthStore) ||
                !float.IsFinite(description.ClearDepth) || description.ClearDepth is < 0 or > 1)
                throw new ArgumentException("Invalid attachment operations.");

            var target = description.PresentationTarget;
            var color = description.ColorTexture;
            var depth = description.DepthTexture;

            if (target is not null)
            {
                if (target.Device != _device) throw new ArgumentException("Target belongs to another device.");
                target.Validate(false); // No native drawable queries while recording.
                if (depth is not null || (description.UseSurfaceDepth && !target.Frame.Drawable.HasDepth))
                    throw new ArgumentException("Invalid presentation depth attachment.");
            }
            else if (description.UseSurfaceDepth) throw new ArgumentException("Surface depth requires a presentation target.");

            int width = target?.Width ?? color!.Width, height = target?.Height ?? color!.Height;

            if (color is not null) ValidateAttachment(color, false);
            if (depth is not null) ValidateAttachment(depth, true);

            int colorIndex = color is null ? -1 : Track(color);
            int depthIndex = depth is null ? -1 : Track(depth);

            _storage!.Add(new(CommandKind.BeginRenderPass)
            {
                Pass = description,
                Texture = new(colorIndex, depthIndex),
                Viewport = new(0, 0, width, height)
            });

            _pass = description;
            _textureSlots.Clear();
            _uniformSlots.Clear();
            _bindings = null;
            _pipeline = _vertices = _indices = -1;
            _isInPass = true;

            void ValidateAttachment(Texture2D texture, bool isDepth)
            {
                if (texture.Device != _device) throw new ArgumentException("Attachment belongs to another device.");
                texture.EnsureAvailable();

                if ((texture.Usage & TextureUsage.RenderTarget) == 0 ||
                    (texture.Format == TextureFormat.Depth32Float) != isDepth ||
                    texture.Width != width || texture.Height != height)
                    throw new ArgumentException("Incompatible attachment usage, format or dimensions.");
            }
        }

        public void SetPipeline(GraphicsPipeline pipeline)
        {
            EnsurePass();
            ArgumentNullException.ThrowIfNull(pipeline);
            if (pipeline.DepthState.TestEnabled && _pass!.DepthTexture is null && !_pass.UseSurfaceDepth)
                throw new ArgumentException("Depth testing requires a depth attachment.");

            _pipeline = Track(pipeline);
            _layout = pipeline.VertexLayout;
            _bindings = pipeline.BindingLayout;
        }

        public void SetVertexBuffer<T>(int slot, Buffer<T> buffer) where T : unmanaged
        {
            EnsurePass();
            if (slot != 0) throw new ArgumentOutOfRangeException(nameof(slot), "Only vertex buffer slot 0 is supported.");
            ArgumentNullException.ThrowIfNull(buffer);

            if (buffer.Usage != BufferUsage.Vertex) throw new ArgumentException("A vertex buffer is required.");

            _vertices = Track(buffer);
            _vertexSize = Unsafe.SizeOf<T>();
        }

        public void SetIndexBuffer<T>(Buffer<T> buffer) where T : unmanaged
        {
            EnsurePass();
            ArgumentNullException.ThrowIfNull(buffer);
            if (buffer.Usage != BufferUsage.Index) throw new ArgumentException("An index buffer is required.");
            if (typeof(T) != typeof(ushort) && typeof(T) != typeof(uint))
                throw new ArgumentException("Index elements must be ushort or uint.");

            _indices = Track(buffer);
            _indexBuffer = (IBufferBackend)buffer.Lifetime.Backend;
            _indexFormat = typeof(T) == typeof(ushort) ? IndexFormat.UInt16 : IndexFormat.UInt32;
        }

        public void SetUniformBuffer<T>(int slot, Buffer<T> buffer) where T : unmanaged
        {
            EnsurePass();
            ArgumentNullException.ThrowIfNull(buffer);
            ValidateSlot(slot);
            if (buffer.Usage != BufferUsage.Uniform) throw new ArgumentException("A uniform buffer is required.");

            int resource = buffer is null ? -1 : Track(buffer);

            if (buffer is not null) _uniformSlots.EnsureCapacity(_uniformSlots.Count + 1);
            _storage!.Add(new(CommandKind.Uniform) { Uniform = new(slot, resource) });

            if (buffer is null) _uniformSlots.Remove(slot);
            else _uniformSlots.Add(slot);
        }

        /// <summary>Binds a texture for subsequent draws; null clears the slot.</summary>
        public void SetTexture(int slot, Texture2D? texture)
        {
            EnsurePass();
            ValidateSlot(slot);
            if (texture is not null && ((texture.Usage & TextureUsage.Sampled) == 0 ||
                texture == _pass!.ColorTexture || texture == _pass.DepthTexture))
                throw new ArgumentException("Texture is not sampleable or aliases a render attachment.");

            int resource = texture is null ? -1 : Track(texture);

            if (texture is not null) _textureSlots.EnsureCapacity(_textureSlots.Count + 1);
            _storage!.Add(new(CommandKind.Texture) { Texture = new(slot, resource) });

            if (texture is null) _textureSlots.Remove(slot);
            else _textureSlots.Add(slot);
        }

        public void SetSampler(int slot, Sampler? sampler)
        {
            EnsurePass();
            ValidateSlot(slot);
            int resource = sampler is null ? -1 : Track(sampler);
            _storage!.Add(new(CommandKind.Sampler) { Texture = new(slot, resource) });
        }

        /// <summary>Copies data now and updates the resource at this point in the submitted stream.
        /// Allowed before, within and after the presentation pass.</summary>
        public void UpdateBuffer<T>(Buffer<T> buffer, ReadOnlySpan<T> data, int elementOffset = 0) where T : unmanaged
        {
            EnsureRecording();
            _device.RequireFeature(GraphicsFeatures.OrderedResourceUpdates);
            ArgumentNullException.ThrowIfNull(buffer);
            buffer.ValidateUpdate(data, elementOffset);
            int resource = Track(buffer);
            _storage!.AddUpdate(CommandKind.BufferUpdate, resource, MemoryMarshal.AsBytes(data),
                checked(elementOffset * Unsafe.SizeOf<T>()), default);
        }

        public void UpdateTexture(Texture2D texture, ReadOnlySpan<byte> data)
        {
            ArgumentNullException.ThrowIfNull(texture);
            UpdateTexture(texture, data, 0, 0, texture.Width, texture.Height);
        }

        /// <summary>Copies tightly packed rows now; execution is ordered relative to draws.</summary>
        public void UpdateTexture(Texture2D texture, ReadOnlySpan<byte> data, int x, int y, int width, int height)
        {
            EnsureRecording();
            _device.RequireFeature(GraphicsFeatures.OrderedResourceUpdates);
            ArgumentNullException.ThrowIfNull(texture);
            texture.ValidateUpdate(data, x, y, width, height);
            int resource = Track(texture);
            _storage!.AddUpdate(CommandKind.TextureUpdate, resource, data, 0, new(x, y, width, height));
        }

        public void Clear(float red, float green, float blue, float alpha = 1)
        {
            EnsurePass();
            _storage!.Add(new(CommandKind.Clear) { Color = new(red, green, blue, alpha) });
        }

        public void SetViewport(int x, int y, int width, int height)
        {
            EnsurePass();
            ArgumentOutOfRangeException.ThrowIfNegative(width);
            ArgumentOutOfRangeException.ThrowIfNegative(height);

            _storage!.Add(new(CommandKind.Viewport) { Viewport = new(x, y, width, height) });
        }

        public void DrawIndexed(int indexCount, int indexOffset = 0)
        {
            EnsurePass();
            if (_pipeline < 0 || _vertices < 0 || _indices < 0)
                throw new InvalidOperationException("Bind a pipeline, vertex buffer and index buffer before drawing.");

            if (_layout!.StrideInBytes != _vertexSize)
                throw new ArgumentException("Vertex buffer element size does not match the layout stride.");

            if (_layout.InstanceDivisor != 0)
                throw new NotSupportedException("DrawIndexed requires a per-vertex layout.");

            ArgumentOutOfRangeException.ThrowIfNegative(indexCount);
            ArgumentOutOfRangeException.ThrowIfNegative(indexOffset);

            int availableIndices = _indexBuffer!.ByteSize / _indexFormat.SizeInBytes();
            ArgumentOutOfRangeException.ThrowIfGreaterThan(indexOffset, availableIndices - indexCount);

            for (int i = 0; i < _bindings!.Textures.Count; i++)
            {
                var binding = _bindings.Textures[i];
                if (!_textureSlots.Contains(binding.Slot))
                    throw new InvalidOperationException($"Bind texture slot {binding.Slot} ('{binding.Name}') before drawing.");
            }
            for (int i = 0; i < _bindings!.Uniforms.Count; i++)
            {
                var binding = _bindings.Uniforms[i];
                if (!_uniformSlots.Contains(binding.Slot))
                    throw new InvalidOperationException($"Bind uniform slot {binding.Slot} ('{binding.Name}') before drawing.");
            }

            _storage!.Add(new(CommandKind.DrawIndexed)
            {
                Draw = new(_pipeline, _vertices, _indices, indexCount, indexOffset, _indexFormat)
            });
        }

        public void DrawIndexedInstanced(int indexCount, int instanceCount, int indexOffset = 0)
        {
            EnsurePass();
            if (_pipeline < 0 || _vertices < 0 || _indices < 0)
                throw new InvalidOperationException("Bind a pipeline, vertex buffer and index buffer before drawing.");

            if (_layout!.StrideInBytes != _vertexSize)
                throw new ArgumentException("Vertex buffer element size does not match the layout stride.");

            ArgumentOutOfRangeException.ThrowIfNegative(indexCount);
            ArgumentOutOfRangeException.ThrowIfNegative(indexOffset);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instanceCount);

            int availableIndices = _indexBuffer!.ByteSize / _indexFormat.SizeInBytes();
            ArgumentOutOfRangeException.ThrowIfGreaterThan(indexOffset, availableIndices - indexCount);

            for (int i = 0; i < _bindings!.Textures.Count; i++)
            {
                var binding = _bindings.Textures[i];
                if (!_textureSlots.Contains(binding.Slot))
                    throw new InvalidOperationException($"Bind texture slot {binding.Slot} ('{binding.Name}') before drawing.");
            }
            for (int i = 0; i < _bindings!.Uniforms.Count; i++)
            {
                var binding = _bindings.Uniforms[i];
                if (!_uniformSlots.Contains(binding.Slot))
                    throw new InvalidOperationException($"Bind uniform slot {binding.Slot} ('{binding.Name}') before drawing.");
            }

            _storage!.Add(new(CommandKind.DrawIndexedInstanced)
            {
                Draw = new(_pipeline, _vertices, _indices, indexCount, indexOffset, _indexFormat, instanceCount)
            });
        }

        public void EndRenderPass()
        {
            EnsurePass();
            _storage!.Add(new(CommandKind.EndRenderPass));
            _isInPass = false;
            _pass = null;
        }

        public CommandBuffer Finish()
        {
            EnsureRecording();
            if (_isInPass) throw new InvalidOperationException("End the render pass before finishing.");
            CommandBuffer result = new(_device, _storage!);
            Close();
            return result;
        }

        public void Dispose()
        {
            if (_isFinished) return;
            if (!_device.IsDisposed) _device.EnsureAvailable();
            var storage = _storage!;
            Close();
            storage.Cancel();
        }

        private void Close()
        {
            _isFinished = true;
            _storage = null;
            _resources.Clear();
            _textureSlots.Clear();
            _uniformSlots.Clear();
            _layout = null;
            _bindings = null;
            _pass = null;
            _device.UnregisterWork(this);
        }

        private void EnsureRecording()
        {
            _device.EnsureAvailable();
            if (_isFinished) throw new InvalidOperationException("The encoder is already finished.");
        }

        private void EnsurePass()
        {
            EnsureRecording();
            if (!_isInPass) throw new InvalidOperationException("Begin a render pass first.");
        }

        private void ValidateSlot(int slot)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(slot);
            if (_device.Information is { } info && slot >= info.MaxTextureSlots)
                throw new ArgumentOutOfRangeException(nameof(slot), "Slot exceeds the device limit.");
        }

        private int Track(GraphicsResource resource)
        {
            ArgumentNullException.ThrowIfNull(resource);
            if (resource.Device != _device) throw new ArgumentException("Resource belongs to another device.");
            resource.EnsureAvailable();
            if (_resources.TryGetValue(resource.Lifetime, out int index)) return index;
            _resources.EnsureCapacity(_resources.Count + 1);
            index = _storage!.Retain(resource.Lifetime);
            _resources.Add(resource.Lifetime, index);
            return index;
        }
    }
}
