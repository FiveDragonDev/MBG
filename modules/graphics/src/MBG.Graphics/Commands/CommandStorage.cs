using MBG.Graphics.Devices;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Rendering;
using MBG.Graphics.Resources;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Textures;
using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace MBG.Graphics.Commands
{
    internal enum CommandKind
    {
        BeginRenderPass, EndRenderPass,
        Clear, Viewport,
        Texture, Uniform, Sampler,
        BufferUpdate, TextureUpdate,
        DrawIndexed, DrawIndexedInstanced,
    }

    internal readonly record struct ViewportPayload(int X, int Y, int Width, int Height);
    internal readonly record struct TexturePayload(int Slot, int Resource);
    internal readonly record struct UniformPayload(int Slot, int Resource);
    internal readonly record struct UpdatePayload(int Resource, int Staging, int Length, int ByteOffset);
    internal readonly record struct DrawPayload(int Pipeline, int Vertices, int Indices, int Count, int Offset, IndexFormat Format, int InstanceCount = 1);

    internal readonly record struct CommandRecord(CommandKind Kind)
    {
        internal ViewportPayload Viewport { get; init; }
        internal Vector4 Color { get; init; }
        internal TexturePayload Texture { get; init; }
        internal UniformPayload Uniform { get; init; }
        internal DrawPayload Draw { get; init; }
        internal UpdatePayload Update { get; init; }
        internal RenderPassDescription? Pass { get; init; }
    }

    internal struct PooledStream<T>
    {
        internal readonly T this[int index] => _items![index];

        internal int Count { get; private set; }

        private T[]? _items;

        internal void EnsureCapacity()
        {
            if (_items is not null && Count < _items.Length) return;

            var next = ArrayPool<T>.Shared.Rent(_items is null ? 16 : checked(_items.Length * 2));
            if (_items is not null)
            {
                _items.AsSpan(0, Count).CopyTo(next);
                ArrayPool<T>.Shared.Return(_items, RuntimeHelpers.IsReferenceOrContainsReferences<T>());
            }
            _items = next;
        }

        internal void Add(T value)
        {
            EnsureCapacity();
            _items![Count++] = value;
        }

        internal void Return()
        {
            var items = _items;
            _items = null;
            Count = 0;
            if (items is not null) ArrayPool<T>.Shared.Return(items, RuntimeHelpers.IsReferenceOrContainsReferences<T>());
        }
    }

    internal sealed class CommandStorage
    {
        private PooledStream<CommandRecord> _commands;
        private PooledStream<ResourceLifetime> _resources;
        private PooledStream<byte[]> _staging;

        internal void AddUpdate(CommandKind kind, int resource, ReadOnlySpan<byte> data, int byteOffset, ViewportPayload region)
        {
            _commands.EnsureCapacity();
            _staging.EnsureCapacity();

            byte[] bytes = ArrayPool<byte>.Shared.Rent(data.Length);
            data.CopyTo(bytes);

            int staging = _staging.Count;
            _staging.Add(bytes);

            Add(new(kind) { Update = new(resource, staging, data.Length, byteOffset), Viewport = region });
        }

        internal void Add(CommandRecord command) => _commands.Add(command);

        internal int Retain(ResourceLifetime resource)
        {
            _resources.EnsureCapacity();
            resource.Retain();
            int index = _resources.Count;
            _resources.Add(resource);
            return index;
        }

        internal void ValidatePresentation()
        {
            for (int i = 0; i < _commands.Count; i++)
                _commands[i].Pass?.PresentationTarget?.Validate(true);
        }

        internal void Execute(IRenderCommandBackend backend)
        {
            for (int i = 0; i < _commands.Count; i++)
            {
                var command = _commands[i];
                switch (command.Kind)
                {
                    case CommandKind.BeginRenderPass:
                        backend.BeginRenderPass(command.Pass!,
                            Resolve<ITexture2DBackend>(command.Texture.Slot),
                            Resolve<ITexture2DBackend>(command.Texture.Resource),
                            command.Viewport.Width, command.Viewport.Height);
                        break;
                    case CommandKind.EndRenderPass:
                        backend.EndRenderPass();
                        break;

                    case CommandKind.Clear:
                        var color = command.Color;
                        backend.Clear(color.X, color.Y, color.Z, color.W);
                        break;
                    case CommandKind.Viewport:
                        var viewport = command.Viewport;
                        backend.SetViewport(viewport.X, viewport.Y, viewport.Width, viewport.Height);
                        break;

                    case CommandKind.Uniform:
                        var uniform = command.Uniform;
                        backend.SetUniform(uniform.Slot, Resolve<IBufferBackend>(uniform.Resource));
                        break;

                    case CommandKind.Texture:
                        var texture = command.Texture;
                        backend.SetTexture(texture.Slot, Resolve<ITexture2DBackend>(texture.Resource));
                        break;
                    case CommandKind.Sampler:
                        var sampler = command.Texture;
                        backend.SetSampler(sampler.Slot, Resolve<ISamplerBackend>(sampler.Resource));
                        break;

                    case CommandKind.BufferUpdate:
                        var update = command.Update;
                        backend.UpdateBuffer(GetBackend<IBufferBackend>(update.Resource),
                            _staging[update.Staging].AsSpan(0, update.Length), update.ByteOffset);
                        break;

                    case CommandKind.TextureUpdate:
                        var upload = command.Update;
                        var region = command.Viewport;
                        backend.UpdateTexture(GetBackend<ITexture2DBackend>(upload.Resource),
                            _staging[upload.Staging].AsSpan(0, upload.Length), region.X, region.Y, region.Width, region.Height);
                        break;

                    case CommandKind.DrawIndexed:
                        var draw = command.Draw;
                        backend.DrawIndexed(GetBackend<IGraphicsPipelineBackend>(draw.Pipeline),
                            GetBackend<IBufferBackend>(draw.Vertices), GetBackend<IBufferBackend>(draw.Indices),
                            draw.Count, draw.Offset, draw.Format);
                        break;

                    case CommandKind.DrawIndexedInstanced:
                        var inst = command.Draw;
                        backend.DrawIndexedInstanced(GetBackend<IGraphicsPipelineBackend>(inst.Pipeline),
                            GetBackend<IBufferBackend>(inst.Vertices), GetBackend<IBufferBackend>(inst.Indices),
                            inst.Count, inst.InstanceCount, inst.Offset, inst.Format);
                        break;

                    default: throw new InvalidOperationException("Unknown command kind.");
                }
            }
        }

        internal void ReturnCommands()
        {
            _commands.Return();
            for (int i = 0; i < _staging.Count; i++) ArrayPool<byte>.Shared.Return(_staging[i]);
            _staging.Return();
        }

        internal void ReleaseResources()
        {
            var resources = _resources;
            _resources = default;

            List<Exception>? errors = null;
            try
            {
                for (int i = 0; i < resources.Count; i++)
                {
                    try { resources[i].Release(); }
                    catch (Exception error) { (errors ??= []).Add(error); }
                }
            }
            finally { resources.Return(); }

            if (errors is not null) throw new AggregateException(errors);
        }

        internal void Cancel()
        {
            ReturnCommands();
            ReleaseResources();
        }

        private T? Resolve<T>(int resource) where T : class => resource < 0 ? null : GetBackend<T>(resource);
        private T GetBackend<T>(int index) where T : class => (T)_resources[index].Backend;
    }
}
