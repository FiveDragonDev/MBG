using System.Runtime.CompilerServices;
using MBG.Graphics.Commands;
using MBG.Graphics.Devices;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Resources.Textures;
using MBG.Graphics.Resources.Vertices;
using Xunit;
using MBG.Graphics.Rendering;

namespace MBG.Graphics.Tests
{
    public sealed class CommandTests
    {
        private sealed class FakeBackend : IGraphicsDeviceBackend, IRenderCommandBackend
        {
            public IRenderCommandBackend Commands => this;
            public GraphicsDeviceInformation? Information { get; set; }
            public List<byte[]> DrawData { get; } = [];
            public bool CaptureDrawData { get; set; }
            public List<ISamplerBackend?> BoundSamplers { get; } = [];

            public List<string> Events { get; } = [];
            public List<IBufferBackend> DrawVertices { get; } = [];
            public List<IGraphicsPipelineBackend> DrawPipelines { get; } = [];
            public List<IBufferBackend> DrawIndices { get; } = [];
            public List<ITexture2DBackend?> BoundTextures { get; } = [];
            public IndexFormat LastIndexFormat { get; private set; }

            public bool FailClear { get; set; }
            public bool FailPipeline { get; set; }
            public bool DelayRetirement { get; set; }
            public bool FailDispose { get; set; }
            public bool FailRetirement { get; set; }
            public bool FailPass { get; set; }
            public bool FailAbort { get; set; }
            public int Aborts { get; private set; }
            public void AbortSubmission()
            {
                Aborts++;
                if (FailAbort) throw new InvalidOperationException("Injected abort failure.");
            }
            public List<FakeResource> Resources { get; } = [];
            public bool Disposed { get; private set; }

            private readonly List<Action> _retirements = [];
            
            public void RetireSubmission(Action release)
            {
                if (DelayRetirement) _retirements.Add(release);
                else release();
                if (FailRetirement) throw new ArgumentException("Injected retirement failure.");
            }
            public void WaitIdle()
            {
                Events.Add("idle");
                var callbacks = _retirements.ToArray();
                _retirements.Clear();
                List<Exception> errors = [];
                foreach (var callback in callbacks)
                {
                    try { callback(); }
                    catch (Exception error) { errors.Add(error); }
                }
                if (errors.Count != 0) throw new AggregateException(errors);
            }

            public void ValidateAccess() { }

            public bool SupportsShaderFormat(ShaderCodeFormat format) => true;

            public IBufferBackend CreateBuffer(BufferUsage usage, int byteSize, ReadOnlySpan<byte> data, BufferUpdateHint updateHint)
            {
                var buffer = Track(new FakeBuffer(usage, byteSize, updateHint));
                buffer.Update(data);
                return buffer;
            }

            public ITexture2DBackend CreateTexture2D(Texture2DDescription description, ReadOnlySpan<byte> data)
                => Track(new FakeTexture(description.Width, description.Height, description.Format));
            public ISamplerBackend CreateSampler(SamplerDescription description) => Track(new FakeSampler());
            public void SetSampler(int slot, ISamplerBackend? sampler)
            {
                (sampler as FakeResource)?.CheckAlive();
                BoundSamplers.Add(sampler);
            }
            public void UpdateBuffer(IBufferBackend buffer, ReadOnlySpan<byte> data, int byteOffset)
            {
                Events.Add("update:buffer");
                buffer.Update(data, byteOffset);
            }
            public void UpdateTexture(ITexture2DBackend texture, ReadOnlySpan<byte> data, int x, int y, int width, int height)
            {
                Events.Add("update:texture");
                texture.Update(data, x, y, width, height);
            }

            public IShaderProgramBackend CreateShaderProgram(ShaderCode vertex, ShaderCode fragment) => Track(new FakeShader());

            public IGraphicsPipelineBackend CreatePipeline(GraphicsPipelineDescription description, IShaderProgramBackend shader)
            {
                if (FailPipeline) throw new ArgumentException("Injected pipeline validation failure.");
                return Track(new FakePipeline((FakeShader)shader));
            }

            public void BeginRenderPass(RenderPassDescription description, ITexture2DBackend? color, ITexture2DBackend? depth, int width, int height)
            {
                (color as FakeResource)?.CheckAlive();
                (depth as FakeResource)?.CheckAlive();
                Events.Add($"begin:{width}:{height}");
                if (FailPass) throw new InvalidOperationException("Injected framebuffer setup failure.");
            }
            public void EndRenderPass() => Events.Add("end");

            public void Clear(float red, float green, float blue, float alpha)
            {
                Events.Add("clear");
                if (FailClear) throw new InvalidOperationException("Injected execution failure.");
            }

            public void SetViewport(int x, int y, int width, int height) => Events.Add("viewport");
            public void SetTexture(int slot, ITexture2DBackend? texture)
            {
                if (texture is FakeResource resource) resource.CheckAlive();
                Events.Add(texture is null ? "texture:null" : "texture:set");
                BoundTextures.Add(texture);
            }

            public void DrawIndexed(IGraphicsPipelineBackend pipeline, IBufferBackend vertices, IBufferBackend indices,
                int indexCount, int indexOffset, IndexFormat indexFormat)
            {
                ((FakePipeline)pipeline).CheckDependencies();
                ((FakeResource)vertices).CheckAlive();
                ((FakeResource)indices).CheckAlive();
                Events.Add($"draw:{indexCount}:{indexOffset}");
                DrawVertices.Add(vertices);
                if (CaptureDrawData) DrawData.Add([.. ((FakeBuffer)vertices).Data]);
                DrawPipelines.Add(pipeline);
                DrawIndices.Add(indices);
                LastIndexFormat = indexFormat;
            }

            public void Present(PresentMode mode) => Events.Add("present");

            private T Track<T>(T resource) where T : FakeResource
            {
                Resources.Add(resource);
                resource.FailDispose = FailDispose;
                return resource;
            }

            public void Dispose() => Disposed = true;
        }

        private abstract class FakeResource : IDisposable
        {
            public int Deletions { get; private set; }
            public bool FailDispose { get; set; }

            public void CheckAlive() => Assert.Equal(0, Deletions);
            public void Dispose()
            {
                Assert.Equal(0, Deletions++);
                if (FailDispose) throw new InvalidOperationException("Injected deletion failure.");
            }
        }

        private sealed class FakeSampler : FakeResource, ISamplerBackend { }
        private sealed class FakeBuffer(BufferUsage usage, int byteSize, BufferUpdateHint hint) : FakeResource, IBufferBackend
        {
            public int ByteSize => byteSize;
            public byte[] Data { get; } = new byte[byteSize];
            public int LastOffset { get; private set; }
            public BufferUpdateHint UpdateHint => hint;
            public BufferUsage Usage => usage;

            public void Update(ReadOnlySpan<byte> data, int byteOffset = 0)
            {
                CheckAlive();
                LastOffset = byteOffset;
                data.CopyTo(Data.AsSpan(byteOffset));
            }

        }
        private sealed class FakeTexture(int width, int height, TextureFormat format) : FakeResource, ITexture2DBackend
        {
            public int Width => width;
            public int Height => height;
            public TextureFormat Format => format;

            public byte[] LastData { get; private set; } = [];
            public (int, int, int, int) LastRegion { get; private set; }
            public void Update(ReadOnlySpan<byte> data, int x, int y, int width, int height)
            {
                CheckAlive();
                LastData = data.ToArray();
                LastRegion = (x, y, width, height);
            }

        }
        private sealed class FakeShader : FakeResource, IShaderProgramBackend
        {
        }
        private sealed class FakePipeline(FakeShader shader) : FakeResource, IGraphicsPipelineBackend
        {
            public void CheckDependencies() { CheckAlive(); shader.CheckAlive(); }
        }

        private static readonly ShaderCode Code = ShaderCode.FromSource(ShaderCodeFormat.Glsl, "fake");
        private sealed class FakeSurface : IPresentationSurfaceBackend
        {
            public DrawableInfo Drawable = new(1, 1, 0, true);
            public int Presents;
            public bool Disposed;
            public bool FailPresent;
            public DrawableInfo GetDrawable() => Drawable;
            public void Present(PresentMode mode)
            {
                Presents++;
                if (FailPresent) throw new InvalidOperationException("Injected presentation failure.");
            }
            public void Dispose() => Disposed = true;
        }
        private static PresentationSurface MakeSurface(GraphicsDevice device, int width, int height) =>
            new(device, new FakeSurface { Drawable = new(width, height, 0, true) });

        [Fact]
        public void UploadOnlyNeedsNoSurfaceAndCopiesSource()
        {
            var backend = new FakeBackend();
            using var device = new GraphicsDevice(backend);
            using var buffer = device.CreateBuffer<byte>(BufferUsage.Vertex, 2);
            using var encoder = device.CreateCommandEncoder();
            byte[] data = [4, 7];
            encoder.UpdateBuffer(buffer, data);
            data[0] = 9;
            using var commands = encoder.Finish();
            device.Submit(commands);
            Assert.Equal(new byte[] { 4, 7 }, ((FakeBuffer)backend.Resources[0]).Data);
            Assert.Equal(new[] { "update:buffer" }, backend.Events);
        }

        [Fact]
        public void FrameCancellationGenerationAndShutdownAreExplicit()
        {
            using var device = new GraphicsDevice(new FakeBackend());
            var native = new FakeSurface { Drawable = new(0, 0, 0) };
            using var surface = new PresentationSurface(device, native);
            Assert.False(surface.TryAcquireFrame(out _));
            native.Drawable = new(4, 4, 1);
            Assert.True(surface.TryAcquireFrame(out var frame));
            using var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(frame.ColorTarget);
            encoder.EndRenderPass();
            using var commands = encoder.Finish();
            native.Drawable = new(4, 4, 2); // Same dimensions, different generation.
            Assert.Throws<InvalidOperationException>(() => device.Submit(commands));
            Assert.Throws<InvalidOperationException>(() => frame.Present());
            frame.Dispose();
            frame.Dispose();
            Assert.True(surface.TryAcquireFrame(out var next));
            Assert.Throws<InvalidOperationException>(() => device.Submit(commands));
            Assert.Throws<InvalidOperationException>(() => frame.Present());
            next.Present(); // No submission/draw is required.
            Assert.Throws<InvalidOperationException>(() => next.Present());
            next.Dispose();
            Assert.Equal(1, native.Presents);
            Assert.True(surface.TryAcquireFrame(out var active));
            device.Dispose();
            active.Dispose();
            Assert.True(native.Disposed);
            Assert.Throws<ObjectDisposedException>(() => active.Present());
        }

        [Fact]
        public void OffscreenAttachmentsSurviveOwnerDisposalAndMultiplePasses()
        {
            var backend = new FakeBackend { DelayRetirement = true };
            using var device = new GraphicsDevice(backend);
            var color = device.CreateTexture2D(new(4, 4, TextureFormat.RGBA8) { Usage = TextureUsage.RenderTarget | TextureUsage.Sampled });
            var depth = device.CreateTexture2D(new(4, 4, TextureFormat.Depth32Float) { Usage = TextureUsage.RenderTarget });
            using var surface = MakeSurface(device, 8, 8);
            Assert.True(surface.TryAcquireFrame(out var frame));
            using var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(new RenderPassDescription(color) { DepthTexture = depth, ColorLoad = AttachmentLoadOperation.Clear });
            Assert.Throws<InvalidOperationException>(() => encoder.BeginRenderPass(frame.ColorTarget));
            Assert.Throws<ArgumentException>(() => encoder.SetTexture(0, color));
            Assert.Throws<ArgumentException>(() => encoder.SetTexture(0, depth));
            encoder.EndRenderPass();
            encoder.BeginRenderPass(frame.ColorTarget);
            encoder.SetTexture(0, color);
            encoder.EndRenderPass();
            using var commands = encoder.Finish();
            color.Dispose();
            depth.Dispose();
            device.Submit(commands);
            frame.Present();
            Assert.All(backend.Resources, r => Assert.Equal(0, r.Deletions));
            Assert.Equal(new[] { "begin:4:4", "end", "begin:8:8", "texture:set", "end" }, backend.Events);
            backend.WaitIdle();
            Assert.All(backend.Resources, r => Assert.Equal(1, r.Deletions));
        }

        [Fact]
        public void AttachmentValidationAndOffscreenOnlySubmission()
        {
            var backend = new FakeBackend();
            using var device = new GraphicsDevice(backend);
            using var color = device.CreateTexture2D(new(4, 4, TextureFormat.RGBA8) { Usage = TextureUsage.RenderTarget });
            using var depth = device.CreateTexture2D(new(2, 4, TextureFormat.Depth32Float) { Usage = TextureUsage.RenderTarget });
            using var sampled = device.CreateTexture2D(4, 4, TextureFormat.RGBA8);
            using var encoder = device.CreateCommandEncoder();
            Assert.Throws<ArgumentException>(() => encoder.BeginRenderPass(new RenderPassDescription(sampled)));
            Assert.Throws<ArgumentException>(() => encoder.BeginRenderPass(new RenderPassDescription(depth)));
            Assert.Throws<ArgumentException>(() => encoder.BeginRenderPass(new RenderPassDescription(color) { DepthTexture = depth }));
            Assert.Throws<ArgumentException>(() => encoder.BeginRenderPass(new RenderPassDescription(color) { DepthTexture = color }));
            Assert.Empty(backend.Events);
            encoder.BeginRenderPass(new RenderPassDescription(color));
            encoder.EndRenderPass();
            using var commands = encoder.Finish();
            device.Submit(commands);
            Assert.Equal(new[] { "begin:4:4", "end" }, backend.Events);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void OffscreenCancellationAndFailedPassReleaseAttachmentsExactlyOnce(bool submit)
        {
            var backend = new FakeBackend { FailPass = true };
            using var device = new GraphicsDevice(backend);
            var texture = device.CreateTexture2D(new(2, 2, TextureFormat.RGBA8) { Usage = TextureUsage.RenderTarget });
            using var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(new RenderPassDescription(texture));
            encoder.EndRenderPass();
            using var commands = encoder.Finish();
            texture.Dispose();
            if (submit)
            {
                Assert.Throws<InvalidOperationException>(() => device.Submit(commands));
                Assert.Equal(1, backend.Aborts);
            }
            commands.Dispose();
            commands.Dispose();
            Assert.Equal(1, backend.Resources[0].Deletions);
            Assert.Throws<InvalidOperationException>(() => device.Submit(commands));
        }
        private static readonly VertexLayout Layout = VertexLayout.For<float>(new VertexAttribute(0, 0, VertexFormat.F32));

        [Fact]
        public void RequiredTexturesAreValidatedPerDrawAndResetPerPass()
        {
            using var device = new GraphicsDevice(new FakeBackend());
            using var surface = MakeSurface(device, 4, 4);
            Assert.True(surface.TryAcquireFrame(out var frame));
            using var encoder = device.CreateCommandEncoder();
            using var pipeline = device.CreateGraphicsPipeline().WithShaders(Code, Code).WithLayout(Layout)
                .WithBindingLayout(new(new TextureBinding("image", 2))).Build();
            using var vertices = device.CreateBuffer<float>(BufferUsage.Vertex, 3);
            using var indices = device.CreateBuffer<ushort>(BufferUsage.Index, [0, 1, 2]);
            using var texture = device.CreateTexture2D(1, 1, TextureFormat.RGBA8);
            for (int pass = 0; pass < 2; pass++)
            {
                encoder.BeginRenderPass(frame.ColorTarget);
                encoder.SetPipeline(pipeline);
                encoder.SetVertexBuffer(0, vertices);
                encoder.SetIndexBuffer(indices);
                Assert.Throws<InvalidOperationException>(() => encoder.DrawIndexed(3));
                encoder.SetTexture(2, texture);
                encoder.DrawIndexed(3);
                encoder.SetTexture(2, null);
                Assert.Throws<InvalidOperationException>(() => encoder.DrawIndexed(3));
                encoder.SetTexture(2, texture);
                if (pass == 1) texture.Dispose(); // Existing binding remains valid.
                encoder.DrawIndexed(3);
                encoder.EndRenderPass();
            }
            using var commands = encoder.Finish();
            device.Submit(commands);
            frame.Present();
        }

        [Fact]
        public void FailedPresentIsTerminalAndOldCancellationDoesNotCancelNextFrame()
        {
            using var device = new GraphicsDevice(new FakeBackend());
            var native = new FakeSurface { FailPresent = true };
            using var surface = new PresentationSurface(device, native);
            Assert.True(surface.TryAcquireFrame(out var frame));
            Assert.Throws<InvalidOperationException>(() => frame.Present());
            Assert.Throws<InvalidOperationException>(() => frame.Present());
            Assert.True(surface.TryAcquireFrame(out var next));
            frame.Dispose();
            native.FailPresent = false;
            next.Present();
            Assert.Equal(2, native.Presents);
        }

        [Fact]
        public void PipelineCreationAndTemporaryShaderCleanupErrorsAreBothPreserved()
        {
            var backend = new FakeBackend { FailPipeline = true, FailDispose = true };
            using var device = new GraphicsDevice(backend);
            var error = Assert.Throws<AggregateException>(() => device.CreateGraphicsPipeline()
                .WithShaders(Code, Code).WithLayout(Layout).Build()).Flatten();
            Assert.Contains(error.InnerExceptions, e => e is ArgumentException);
            Assert.Contains(error.InnerExceptions, e => e is InvalidOperationException);
            Assert.Equal(1, Assert.Single(backend.Resources).Deletions);
        }

        [Fact]
        public void ExecutionAbortAndMultipleDeletionFailuresStillReleaseAllStorage()
        {
            var backend = new FakeBackend { FailClear = true, FailAbort = true, FailDispose = true };
            using var device = new GraphicsDevice(backend);
            using var surface = MakeSurface(device, 4, 4);
            Assert.True(surface.TryAcquireFrame(out var frame));
            using var encoder = device.CreateCommandEncoder();
            var t1 = device.CreateTexture2D(1, 1, TextureFormat.RGBA8);
            var t2 = device.CreateTexture2D(1, 1, TextureFormat.RGBA8);
            encoder.BeginRenderPass(frame.ColorTarget);
            encoder.SetTexture(0, t1); encoder.SetTexture(1, t2); encoder.Clear(0, 0, 0);
            encoder.EndRenderPass();
            using var commands = encoder.Finish(); t1.Dispose(); t2.Dispose();
            var error = Assert.Throws<AggregateException>(() => device.Submit(commands)).Flatten();
            Assert.Equal(4, error.InnerExceptions.Count);
            Assert.All(backend.Resources, resource => Assert.Equal(1, resource.Deletions));
            commands.Dispose(); encoder.Dispose(); frame.Dispose();
            Assert.True(surface.TryAcquireFrame(out var next));
            using var replacement = device.CreateCommandEncoder();
            replacement.BeginRenderPass(next.ColorTarget); replacement.EndRenderPass();
            using var newCommands = replacement.Finish(); device.Submit(newCommands); next.Present();
            Assert.Throws<InvalidOperationException>(() => device.Submit(commands));
        }

        [Fact]
        public void UnsupportedResourceFeaturesFailBeforeBackendAllocationOrRecording()
        {
            var backend = new FakeBackend
            {
                Information = new("fake", "1", "1", "fake", "fake", 16, 8, 8, GraphicsFeatures.None)
            };
            using var device = new GraphicsDevice(backend);
            Assert.Throws<NotSupportedException>(() => device.CreateSampler());
            Assert.Throws<NotSupportedException>(() => device.CreateTexture2D(1, 1, TextureFormat.RGBA8));
            Assert.Empty(backend.Resources);
            using var buffer = device.CreateBuffer<byte>(BufferUsage.Vertex, 1);
            using var encoder = device.CreateCommandEncoder();
            Assert.Throws<NotSupportedException>(() => encoder.UpdateBuffer(buffer, new byte[] { 1 }));
            using var commands = encoder.Finish();
            device.Submit(commands);
            Assert.Empty(backend.Events);
        }

        [Fact]
        public void BuilderSnapshotsAndRepeatedBuildsAreIndependent()
        {
            var backend = new FakeBackend();
            using var device = new GraphicsDevice(backend);
            TextureBinding[] bindings = [new("image", 0)];
            VertexAttribute[] attributes = [new(0, 0, VertexFormat.F32)];
            var builder = device.CreateGraphicsPipeline().WithShaders(Code, Code)
                .WithLayout(new VertexLayout(4, attributes)).WithBindingLayout(new PipelineLayout(bindings));
            var snapshot = builder.ToDescription();
            bindings[0] = new("changed", 9);
            attributes[0] = new(7, 0, VertexFormat.F32);
            using var first = builder.Build();
            using var second = builder.Build();
            builder.WithBindingLayout(PipelineLayout.Empty).WithBlendState(BlendState.AlphaBlend)
                .WithDepthState(DepthState.ReadWrite).WithTopology(PrimitiveTopology.Lines);
            using var third = builder.Build();
            Assert.Equal(new TextureBinding("image", 0), Assert.Single(snapshot.BindingLayout.Textures));
            Assert.Equal(0, snapshot.VertexLayout.Attributes[0].Location);
            Assert.Equal(BlendState.Opaque, first.BlendState);
            Assert.Equal(DepthState.Disabled, second.DepthState);
            Assert.Equal(PrimitiveTopology.Triangles, snapshot.Topology);
            Assert.Equal(PrimitiveTopology.Lines, third.Topology);
            Assert.Equal(3, backend.Resources.OfType<FakeShader>().Count());
            Assert.Equal(3, backend.Resources.OfType<FakePipeline>().Count());
            using var fromSnapshot = device.CreateGraphicsPipeline(snapshot);
            Assert.Equal(BlendState.Opaque, fromSnapshot.BlendState);
            Assert.Throws<NotSupportedException>(() => ((IList<TextureBinding>)snapshot.BindingLayout.Textures)[0] = new("bad", 1));
        }

        [Fact]
        public void ShaderCodeCannotMutateDescriptionThroughCallerOrExposedMemory()
        {
            byte[] bytes = [1, 2, 3];
            var code = new ShaderCode(ShaderCodeFormat.SpirV, bytes);
            var description = new GraphicsPipelineDescription(Layout, code, code);
            bytes[0] = 9;
            Assert.True(System.Runtime.InteropServices.MemoryMarshal.TryGetArray(code.Data, out var exposed));
            exposed.Array![exposed.Offset] = 8;
            Assert.Equal(new byte[] { 1, 2, 3 }, description.VertexShader!.Data.ToArray());
        }

        [Fact]
        public void LayoutConflictsLimitsAndCapabilitiesFailBeforeAllocation()
        {
            Assert.Throws<ArgumentException>(() => new PipelineLayout(new("image", 0), new("image", 1)));
            Assert.Throws<ArgumentException>(() => new PipelineLayout(new("image", 0), new("other", 0)));
            Assert.Throws<ArgumentException>(() => new PipelineLayout(new TextureBinding(" ", 0)));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PipelineLayout(new TextureBinding("image", -1)));
            var backend = new FakeBackend { Information = new("fake", "1", "1", "", "", 8, 2, 4, GraphicsFeatures.IndexedTriangles) };
            using var device = new GraphicsDevice(backend);
            var builder = device.CreateGraphicsPipeline().WithShaders(Code, Code).WithLayout(Layout);
            Assert.Throws<ArgumentOutOfRangeException>(() => builder.WithBindingLayout(new(new TextureBinding("image", 2))).Build());
            builder.WithBindingLayout(PipelineLayout.Empty);
            Assert.Throws<NotSupportedException>(() => builder.WithBlendState(BlendState.AlphaBlend).Build());
            builder.WithBlendState(BlendState.Opaque);
            Assert.Throws<NotSupportedException>(() => builder.WithDepthState(DepthState.ReadOnly).Build());
            builder.WithDepthState(DepthState.Disabled);
            Assert.Throws<NotSupportedException>(() => builder.WithTopology(PrimitiveTopology.Lines).Build());
            Assert.Empty(backend.Resources);
        }

        [Fact]
        public void CreationFailureReleasesTemporaryProgramButNotBorrowedProgram()
        {
            var backend = new FakeBackend { FailPipeline = true };
            using var device = new GraphicsDevice(backend);
            var builder = device.CreateGraphicsPipeline().WithShaders(Code, Code).WithLayout(Layout);
            Assert.Throws<ArgumentException>(() => builder.Build());
            Assert.Equal(1, Assert.Single(backend.Resources).Deletions);
            using var shader = device.CreateShaderProgram(Code, Code);
            builder.WithShader(shader);
            Assert.Throws<ArgumentException>(() => builder.Build());
            Assert.Equal(0, backend.Resources[1].Deletions);
            backend.FailPipeline = false;
            var description = builder.ToDescription();
            var first = builder.Build();
            var second = builder.Build();
            shader.Dispose();
            first.Dispose();
            Assert.Equal(0, backend.Resources[1].Deletions);
            ((FakePipeline)backend.Resources[^1]).CheckDependencies();
            second.Dispose();
            Assert.Equal(1, backend.Resources[1].Deletions);
            Assert.Throws<ObjectDisposedException>(() => device.CreateGraphicsPipeline(description));
        }

        [Fact]
        public void RenderStatePresetsAndValidationAreExplicit()
        {
            Assert.False(BlendState.Opaque.Enabled);
            Assert.Equal(ColorWriteMask.All, BlendState.Opaque.WriteMask);
            Assert.True(BlendState.AlphaBlend.Enabled);
            Assert.Equal(BlendFactor.SourceAlpha, BlendState.AlphaBlend.SourceColor);
            Assert.Equal(BlendFactor.One, BlendState.AlphaBlend.SourceAlpha);
            Assert.Equal(BlendFactor.OneMinusSourceAlpha, BlendState.AlphaBlend.DestinationColor);
            Assert.Equal(BlendFactor.OneMinusSourceAlpha, BlendState.AlphaBlend.DestinationAlpha);
            Assert.False(DepthState.Disabled.WriteEnabled);
            Assert.False(DepthState.ReadOnly.WriteEnabled);
            Assert.True(DepthState.ReadWrite.WriteEnabled);
            Assert.Equal(CompareOperation.Less, DepthState.ReadWrite.Compare);
            using var device = new GraphicsDevice(new FakeBackend());
            var builder = device.CreateGraphicsPipeline().WithShaders(Code, Code).WithLayout(Layout);
            Assert.Throws<ArgumentOutOfRangeException>(() => builder.WithBlendState(new() { WriteMask = (ColorWriteMask)16 }).Build());
            builder.WithBlendState(BlendState.Opaque);
            Assert.Throws<ArgumentException>(() => builder.WithDepthState(new() { WriteEnabled = true }).Build());
            builder.WithDepthState(DepthState.Disabled);
            Assert.Throws<ArgumentOutOfRangeException>(() => builder.WithRasterizerState(new() { CullMode = (CullMode)99 }).Build());
        }

        [Fact]
        public void CapacityAndElementOffsetsAreCheckedAndConvertedToBytes()
        {
            var backend = new FakeBackend();
            using var device = new GraphicsDevice(backend);
            using var buffer = device.CreateBuffer<int>(BufferUsage.Vertex, 4, BufferUpdateHint.Dynamic);
            var native = Assert.IsType<FakeBuffer>(Assert.Single(backend.Resources));
            Assert.Equal(16, buffer.ByteSize);
            Assert.Equal(4, buffer.ElementCount);
            Assert.Equal(BufferUpdateHint.Dynamic, buffer.UpdateHint);
            buffer.Update([42, 43], 1);
            Assert.Equal(4, native.LastOffset);
            Assert.Equal([0, 42, 43, 0], System.Runtime.InteropServices.MemoryMarshal.Cast<byte, int>(native.Data).ToArray());
            buffer.Update([], 4);
            Assert.Throws<ArgumentException>(() => buffer.Update([1, 2], 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Update([1], -1));
            Assert.Throws<OverflowException>(() => device.CreateBuffer<long>(BufferUsage.Vertex, int.MaxValue));
            Assert.Throws<ArgumentOutOfRangeException>(() => device.CreateBuffer<int>(BufferUsage.Vertex, -1));
            using var zero = device.CreateBuffer<int>(BufferUsage.Vertex, 0);
            zero.Update([]);
            Assert.Throws<ArgumentException>(() => zero.Update([1]));
            using var initialized = device.CreateBuffer<int>(BufferUsage.Index, [12, 13]);
            Assert.Equal(8, initialized.ByteSize);
        }

        [Fact]
        public void RecordedUpdatesCopySourceAndPreserveTwoDrawVersionsAfterPublicDisposal()
        {
            var backend = new FakeBackend { CaptureDrawData = true };
            using var device = new GraphicsDevice(backend);
            using var surface = MakeSurface(device, 1, 1);
            surface.TryAcquireFrame(out var frame);
            using var pipeline = device.CreateGraphicsPipeline().WithVertexShader(Code).WithFragmentShader(Code).WithLayout(Layout).Build();
            using var vertices = device.CreateBuffer<float>(BufferUsage.Vertex, 2, BufferUpdateHint.Streaming);
            using var indices = device.CreateBuffer<ushort>(BufferUsage.Index, [0]);
            using var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(frame!.ColorTarget);
            encoder.SetPipeline(pipeline);
            encoder.SetVertexBuffer(0, vertices);
            encoder.SetIndexBuffer(indices);
            float[] source = [10, 11];
            encoder.UpdateBuffer(vertices, source);
            encoder.DrawIndexed(1);
            source[0] = 20;
            encoder.UpdateBuffer(vertices, source.AsSpan(0, 1), 1);
            encoder.DrawIndexed(1);
            source[0] = 99;
            vertices.Dispose();
            Assert.Throws<ObjectDisposedException>(() => encoder.UpdateBuffer(vertices, source));
            encoder.EndRenderPass();
            using var commands = encoder.Finish();
            Assert.Empty(backend.Events);
            device.Submit(commands);
            Assert.Equal(new[] { "begin:1:1", "update:buffer", "draw:1:0", "update:buffer", "draw:1:0", "end" }, backend.Events);
            Assert.Equal([10, 11], System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(backend.DrawData[0]).ToArray());
            Assert.Equal([10, 20], System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(backend.DrawData[1]).ToArray());
        }

        [Fact]
        public void TextureUploadsAndIndependentSamplersRetainTheirResources()
        {
            var backend = new FakeBackend();
            using var device = new GraphicsDevice(backend);
            using var surface = MakeSurface(device, 2, 2);
            surface.TryAcquireFrame(out var frame);
            using var texture = device.CreateTexture2D(new Texture2DDescription(3, 2, TextureFormat.RGB8));
            using var nearest = device.CreateSampler(new() { Filter = TextureFilter.Nearest });
            using var linear = device.CreateSampler();
            using var encoder = device.CreateCommandEncoder();
            byte[] pixels = [1, 2, 3, 4, 5, 6];
            texture.Update(pixels, 1, 0, 1, 2);
            encoder.UpdateTexture(texture, pixels, 2, 0, 1, 2);
            pixels[0] = 99;
            encoder.BeginRenderPass(frame!.ColorTarget);
            encoder.SetTexture(0, texture);
            encoder.SetSampler(0, nearest);
            encoder.SetTexture(1, texture);
            encoder.SetSampler(1, linear);
            encoder.SetSampler(1, null);
            encoder.EndRenderPass();
            texture.Dispose(); nearest.Dispose(); linear.Dispose();
            using var commands = encoder.Finish();
            device.Submit(commands);
            var native = Assert.IsType<FakeTexture>(backend.Resources[0]);
            Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6 }, native.LastData);
            Assert.Equal((2, 0, 1, 2), native.LastRegion);
            Assert.Same(backend.BoundTextures[0], backend.BoundTextures[1]);
            Assert.NotSame(backend.BoundSamplers[0], backend.BoundSamplers[1]);
            Assert.Null(backend.BoundSamplers[2]);
            Assert.All(backend.Resources, resource => Assert.Equal(1, resource.Deletions));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void CancelReturnsStagingAndReleasesUpdateTargets(bool finish)
        {
            var backend = new FakeBackend();
            using var device = new GraphicsDevice(backend);
            using var surface = MakeSurface(device, 1, 1);
            surface.TryAcquireFrame(out var frame);
            var buffer = device.CreateBuffer<byte>(BufferUsage.Vertex, 1024);
            using var encoder = device.CreateCommandEncoder();
            encoder.UpdateBuffer(buffer, new byte[1024]);
            var storage = typeof(CommandEncoder).GetField("_storage", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(encoder)!;
            var staging = storage.GetType().GetField("_staging", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var items = staging.FieldType.GetField("_items", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            Assert.NotNull(items.GetValue(staging.GetValue(storage)));
            buffer.Dispose();
            if (finish)
            {
                encoder.BeginRenderPass(frame!.ColorTarget);
                encoder.EndRenderPass();
                encoder.Finish().Dispose();
            }
            else encoder.Dispose();
            Assert.Null(items.GetValue(staging.GetValue(storage)));
            Assert.Equal(1, backend.Resources[0].Deletions);
            Assert.Empty(backend.Events);
        }

        [Fact]
        public void KnownLimitsAndInvalidDescriptorsFailDuringRecordingOrCreation()
        {
            var backend = new FakeBackend { Information = new("fake", "1", "1", "", "", 8, 2, 4,
                GraphicsFeatures.Textures2D | GraphicsFeatures.Samplers | GraphicsFeatures.OrderedResourceUpdates) };
            using var device = new GraphicsDevice(backend);
            using var surface = MakeSurface(device, 1, 1);
            surface.TryAcquireFrame(out var frame);
            using var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(frame!.ColorTarget);
            Assert.Throws<ArgumentOutOfRangeException>(() => encoder.SetTexture(2, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => encoder.SetSampler(2, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => encoder.SetSampler(-1, null));
            Assert.Throws<ArgumentException>(() => device.CreateTexture2D(new(9, 1, TextureFormat.R8)));
            Assert.Throws<ArgumentOutOfRangeException>(() => device.CreateSampler(new() { Filter = (TextureFilter)99 }));
            Assert.Throws<ArgumentException>(() => device.CreateTexture2D(new(2, 2, TextureFormat.RGB8), [1]));
            using var texture = device.CreateTexture2D(2, 2, TextureFormat.R8);
            Assert.Throws<ArgumentException>(() => encoder.UpdateTexture(texture, [1], 2, 0, 1, 1));
            Assert.Empty(backend.Events);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void LargeCancellationAndPoolReuseKeepOutstandingStreamsIndependent(bool finish)
        {
            var backend = new FakeBackend { DelayRetirement = true };
            using var device = new GraphicsDevice(backend);
            using var surface = MakeSurface(device, 7, 9);
            surface.TryAcquireFrame(out var frame);
            var oldTexture = device.CreateTexture2D(1, 1, TextureFormat.R8);
            using var oldEncoder = device.CreateCommandEncoder();
            oldEncoder.BeginRenderPass(frame!.ColorTarget);
            oldEncoder.SetTexture(0, oldTexture);
            oldEncoder.EndRenderPass();
            using var oldCommands = oldEncoder.Finish();
            oldTexture.Dispose();

            for (int pass = 0; pass < 3; pass++)
            {
                var texture = device.CreateTexture2D(1, 1, TextureFormat.R8);
                using var encoder = device.CreateCommandEncoder();
                encoder.BeginRenderPass(frame!.ColorTarget);
                for (int i = 0; i < 10000; i++) encoder.SetTexture(0, texture);
                texture.Dispose();
                if (finish)
                {
                    encoder.EndRenderPass();
                    using var commands = encoder.Finish();
                    commands.Dispose();
                    Assert.Throws<InvalidOperationException>(() => device.Submit(commands));
                }
                encoder.Dispose();
                Assert.Equal(1, backend.Resources[^1].Deletions);
                Assert.Equal(0, backend.Resources[0].Deletions);
            }
            Assert.Empty(backend.Events);
            device.Submit(oldCommands);
            Assert.Equal(new[] { "begin:7:9", "texture:set", "end" }, backend.Events);
            frame!.Present();
            surface.TryAcquireFrame(out frame);

            // Reuse CPU command arrays while old native retention is still outstanding.
            using var next = device.CreateCommandEncoder();
            next.BeginRenderPass(frame!.ColorTarget);
            next.Clear(1, 0, 0);
            next.EndRenderPass();
            using var nextCommands = next.Finish();
            device.Submit(nextCommands);
            oldCommands.Dispose();
            Assert.Equal(0, backend.Resources[0].Deletions);
            backend.WaitIdle();
            Assert.All(backend.Resources, resource => Assert.Equal(1, resource.Deletions));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void RetirementErrorsDoNotReleaseTwice(bool delayed)
        {
            var backend = new FakeBackend { FailClear = true, FailRetirement = true, DelayRetirement = delayed };
            using var device = new GraphicsDevice(backend);
            using var surface = MakeSurface(device, 1, 1);
            surface.TryAcquireFrame(out var frame);
            var texture = device.CreateTexture2D(1, 1, TextureFormat.R8);
            using var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(frame!.ColorTarget);
            encoder.SetTexture(0, texture);
            encoder.Clear(0, 0, 0);
            encoder.SetTexture(0, null);
            encoder.EndRenderPass();
            using var commands = encoder.Finish();
            texture.Dispose();
            var error = Assert.Throws<AggregateException>(() => device.Submit(commands));
            Assert.IsType<InvalidOperationException>(error.InnerExceptions[0]);
            Assert.IsType<ArgumentException>(error.InnerExceptions[1]);
            commands.Dispose();
            Assert.Throws<InvalidOperationException>(() => device.Submit(commands));
            Assert.DoesNotContain("texture:null", backend.Events);
            backend.WaitIdle();
            Assert.Equal(1, backend.Resources[0].Deletions);
        }

        [Fact]
        public void InvalidDrawRangesPreserveBindingsAndDisposedWrappersAreNotNeeded()
        {
            var backend = new FakeBackend();
            using var device = new GraphicsDevice(backend);
            using var shader = device.CreateShaderProgram(Code, Code);
            var pipeline = device.CreateGraphicsPipeline().WithShader(shader).WithLayout(Layout).Build();
            var vertices = device.CreateBuffer<float>(BufferUsage.Vertex, [0]);
            var indices = device.CreateBuffer<ushort>(BufferUsage.Index, [0]);
            using var surface = MakeSurface(device, 1, 1);
            surface.TryAcquireFrame(out var frame);
            using var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(frame!.ColorTarget);
            encoder.SetPipeline(pipeline);
            encoder.SetVertexBuffer(0, vertices);
            encoder.SetIndexBuffer(indices);
            pipeline.Dispose();
            vertices.Dispose();
            indices.Dispose();
            Assert.Throws<ArgumentOutOfRangeException>(() => encoder.DrawIndexed(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => encoder.DrawIndexed(1, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => encoder.DrawIndexed(int.MaxValue));
            Assert.Throws<ArgumentOutOfRangeException>(() => encoder.DrawIndexed(1, int.MaxValue));
            encoder.DrawIndexed(1);
            encoder.EndRenderPass();
            using var commands = encoder.Finish();
            device.Submit(commands);
            Assert.Single(backend.DrawVertices);
        }

        [Fact]
        public void WarmCommandRecordingDoesNotAllocatePerCommand()
        {
            using var device = new GraphicsDevice(new FakeBackend());
            using var shader = device.CreateShaderProgram(Code, Code);
            using var pipeline = device.CreateGraphicsPipeline().WithShader(shader).WithLayout(Layout).Build();
            using var vertices = device.CreateBuffer<float>(BufferUsage.Vertex, [0]);
            using var indices = device.CreateBuffer<ushort>(BufferUsage.Index, [0]);
            using var texture = device.CreateTexture2D(1, 1, TextureFormat.R8);
            using var surface = MakeSurface(device, 1, 1);
            surface.TryAcquireFrame(out var frame);
            for (int warmup = 0; warmup < 10; warmup++) Record(10000);
            long small = Measure(1);
            long large = Measure(10000);
            Assert.True(large <= small + 256, $"1 command: {small} B; 10000 commands: {large} B");

            long Measure(int count)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                Record(count);
                return GC.GetAllocatedBytesForCurrentThread() - before;
            }
            void Record(int count)
            {
                using var encoder = device.CreateCommandEncoder();
                encoder.BeginRenderPass(frame!.ColorTarget);
                encoder.SetPipeline(pipeline);
                encoder.SetVertexBuffer(0, vertices);
                encoder.SetIndexBuffer(indices);
                for (int i = 0; i < count; i++)
                {
                    encoder.Clear(i, 0, 0);
                    encoder.SetViewport(i, 0, 1, 1);
                    encoder.SetTexture(0, texture);
                    encoder.DrawIndexed(1);
                }
                encoder.EndRenderPass();
                using var commands = encoder.Finish();
            }
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void RecordedResourcesSurvivePublicDisposalAndRetireExactlyOnce(bool delayed, bool fail)
        {
            var backend = new FakeBackend { DelayRetirement = delayed, FailClear = fail };
            using var device = new GraphicsDevice(backend);
            var shader = device.CreateShaderProgram(Code, Code);
            var pipeline = device.CreateGraphicsPipeline().WithShader(shader).WithLayout(Layout).Build();
            shader.Dispose();
            var vertices = device.CreateBuffer<float>(BufferUsage.Vertex, [0]);
            var indices = device.CreateBuffer<ushort>(BufferUsage.Index, [0]);
            var texture = device.CreateTexture2D(1, 1, TextureFormat.R8);
            using var surface = MakeSurface(device, 1, 1);
            surface.TryAcquireFrame(out var frame);
            using var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(frame!.ColorTarget);
            encoder.SetPipeline(pipeline);
            encoder.SetVertexBuffer(0, vertices);
            encoder.SetIndexBuffer(indices);
            encoder.SetTexture(0, texture);
            encoder.DrawIndexed(1);
            encoder.DrawIndexed(1);
            pipeline.Dispose();
            vertices.Dispose();
            indices.Dispose();
            texture.Dispose();
            Assert.Throws<ObjectDisposedException>(() => encoder.SetVertexBuffer(0, vertices));
            Assert.Throws<ObjectDisposedException>(() => encoder.SetTexture(0, texture));
            Assert.Throws<ObjectDisposedException>(() => encoder.SetPipeline(pipeline));
            Assert.Throws<ObjectDisposedException>(() => vertices.Update([1]));
            Assert.Throws<ObjectDisposedException>(() => texture.Update([1]));
            Assert.Throws<ObjectDisposedException>(() => device.CreateGraphicsPipeline().WithShader(shader));
            encoder.Clear(0, 0, 0); // Failure after draws have already issued work.
            encoder.EndRenderPass();
            using var commands = encoder.Finish();
            encoder.Dispose();
            Assert.All(backend.Resources, r => Assert.Equal(0, r.Deletions));
            if (fail) Assert.Throws<InvalidOperationException>(() => device.Submit(commands));
            else device.Submit(commands);
            Assert.Equal(2, backend.DrawVertices.Count);
            commands.Dispose();
            commands.Dispose();
            Assert.Throws<InvalidOperationException>(() => device.Submit(commands));
            Assert.All(backend.Resources, r => Assert.Equal(delayed ? 0 : 1, r.Deletions));
            backend.WaitIdle();
            Assert.All(backend.Resources, r => Assert.Equal(1, r.Deletions));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void CancellationAndFinishTransferReleaseUniqueRetention(bool finish)
        {
            var backend = new FakeBackend();
            using var device = new GraphicsDevice(backend);
            var texture = device.CreateTexture2D(1, 1, TextureFormat.R8);
            using var surface = MakeSurface(device, 1, 1);
            surface.TryAcquireFrame(out var frame);
            var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(frame!.ColorTarget);
            encoder.SetTexture(0, texture);
            encoder.SetTexture(1, texture);
            texture.Dispose();
            Assert.Empty(backend.Events);
            if (finish)
            {
                encoder.EndRenderPass();
                var commands = encoder.Finish();
                encoder.Dispose();
                Assert.Equal(0, backend.Resources[0].Deletions);
                commands.Dispose();
                commands.Dispose();
                Assert.Throws<InvalidOperationException>(() => device.Submit(commands));
            }
            encoder.Dispose();
            encoder.Dispose();
            Assert.Equal(1, backend.Resources[0].Deletions);
            Assert.Empty(backend.Events);
        }

        [Fact]
        public void SharedShaderAndTemporaryShaderHaveDependencyOwnership()
        {
            var backend = new FakeBackend();
            using var device = new GraphicsDevice(backend);
            var shader = device.CreateShaderProgram(Code, Code);
            var first = device.CreateGraphicsPipeline().WithShader(shader).WithLayout(Layout).Build();
            var second = device.CreateGraphicsPipeline().WithShader(shader).WithLayout(Layout).Build();
            first.Dispose();
            Assert.False(shader.IsDisposed); // First pipeline did not take caller ownership.
            shader.Dispose();
            ((FakePipeline)backend.Resources[2]).CheckDependencies();
            Assert.Equal(0, backend.Resources[0].Deletions);
            using (var vertices = device.CreateBuffer<float>(BufferUsage.Vertex, [0]))
            using (var indices = device.CreateBuffer<ushort>(BufferUsage.Index, [0]))
            using (var encoder = device.CreateCommandEncoder())
            {
                using var surface = MakeSurface(device, 1, 1);
                surface.TryAcquireFrame(out var frame);
                encoder.BeginRenderPass(frame!.ColorTarget);
                encoder.SetPipeline(second);
                encoder.SetVertexBuffer(0, vertices);
                encoder.SetIndexBuffer(indices);
                encoder.DrawIndexed(1);
                encoder.EndRenderPass();
                using var commands = encoder.Finish();
                device.Submit(commands);
                Assert.Single(backend.DrawVertices);
            }
            second.Dispose();
            var temporary = device.CreateGraphicsPipeline().WithVertexShader(Code).WithFragmentShader(Code).WithLayout(Layout).Build();
            temporary.Dispose();
            Assert.All(backend.Resources, r => Assert.Equal(1, r.Deletions));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ShutdownCancelsForgottenWorkAndContinuesCleanup(bool fail)
        {
            var backend = new FakeBackend { FailDispose = fail };
            var device = new GraphicsDevice(backend);
            var texture = device.CreateTexture2D(1, 1, TextureFormat.R8);
            var shader = device.CreateShaderProgram(Code, Code);
            var pipeline = device.CreateGraphicsPipeline().WithShader(shader).WithLayout(Layout).Build();
            using var surface = MakeSurface(device, 1, 1);
            surface.TryAcquireFrame(out var frame);
            var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(frame!.ColorTarget);
            encoder.SetTexture(0, texture);
            encoder.SetPipeline(pipeline);
            var finished = device.CreateCommandEncoder();
            finished.BeginRenderPass(frame!.ColorTarget);
            finished.SetTexture(0, texture);
            finished.EndRenderPass();
            var commands = finished.Finish();
            if (fail) Assert.Throws<AggregateException>(device.Dispose);
            else device.Dispose();
            Assert.True(backend.Disposed);
            Assert.True(texture.IsDisposed);
            Assert.All(backend.Resources, r => Assert.Equal(1, r.Deletions));
            Assert.Throws<ObjectDisposedException>(() => encoder.Clear(0, 0, 0));
            Assert.Throws<ObjectDisposedException>(() => device.Submit(commands));
            Assert.True(pipeline.IsDisposed);
            texture.Dispose();
            encoder.Dispose();
            commands.Dispose();
            device.Dispose();
        }

        [Fact]
        public void ShutdownDrainsSubmittedNativeRetentionBeforeBackendDisposal()
        {
            var backend = new FakeBackend { DelayRetirement = true };
            var device = new GraphicsDevice(backend);
            var texture = device.CreateTexture2D(1, 1, TextureFormat.R8);
            using var surface = MakeSurface(device, 1, 1);
            surface.TryAcquireFrame(out var frame);
            using var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(frame!.ColorTarget);
            encoder.SetTexture(0, texture);
            encoder.EndRenderPass();
            using var commands = encoder.Finish();
            texture.Dispose();
            device.Submit(commands);
            Assert.Equal(0, backend.Resources[0].Deletions);
            device.Dispose();
            Assert.Equal(1, backend.Resources[0].Deletions);
            Assert.True(backend.Disposed);
        }

        [Fact]
        public void MultipleSubmissionsBeforePresent()
        {
            var backend = new FakeBackend();
            using var device = new GraphicsDevice(backend);
            using var surface = MakeSurface(device, 1, 1);
            surface.TryAcquireFrame(out var frame);
            using var first = device.CreateCommandEncoder();
            first.BeginRenderPass(frame!.ColorTarget);
            first.EndRenderPass();
            using var firstCommands = first.Finish();
            device.Submit(firstCommands);
            using var second = device.CreateCommandEncoder();
            var texture = device.CreateTexture2D(1, 1, TextureFormat.R8);
            second.BeginRenderPass(frame!.ColorTarget);
            second.SetTexture(0, texture);
            second.EndRenderPass();
            using var commands = second.Finish();
            texture.Dispose();
            device.Submit(commands);
            frame.Present();
            Assert.Equal(1, backend.Resources[0].Deletions);
        }

        [Fact]
        public void RecordingIsDeferredAndDrawsCaptureBindingsInOrder()
        {
            FakeBackend backend = new();
            using GraphicsDevice device = new(backend);
            using var shader = device.CreateShaderProgram(Code, Code);
            using var pipeline = device.CreateGraphicsPipeline().WithShader(shader).WithLayout(Layout).Build();
            using var first = device.CreateBuffer<float>(BufferUsage.Vertex, [0, 1, 2]);
            using var secondPipeline = device.CreateGraphicsPipeline().WithShader(shader).WithLayout(Layout).Build();
            using var secondIndices = device.CreateBuffer<uint>(BufferUsage.Index, [2, 1, 0]);
            using var secondTexture = device.CreateTexture2D(1, 1, TextureFormat.R8);
            using var second = device.CreateBuffer<float>(BufferUsage.Vertex, [2, 1, 0]);
            using var indices = device.CreateBuffer<ushort>(BufferUsage.Index, [0, 1, 2]);
            using var texture = device.CreateTexture2D(1, 1, TextureFormat.RGBA8);

            using var surface = MakeSurface(device, 32, 24);
            surface.TryAcquireFrame(out var frame);

            var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(frame!.ColorTarget);
            encoder.Clear(0, 0, 0);
            encoder.SetPipeline(pipeline);

            encoder.SetVertexBuffer(0, first);
            encoder.SetIndexBuffer(indices);
            encoder.SetTexture(0, texture);

            encoder.DrawIndexed(3);

            encoder.SetViewport(1, 2, 3, 4);
            encoder.SetVertexBuffer(0, second);
            encoder.SetPipeline(secondPipeline);
            encoder.SetIndexBuffer(secondIndices);
            encoder.SetTexture(0, secondTexture);
            encoder.Clear(1, 0, 0);
            encoder.SetTexture(0, null);

            encoder.DrawIndexed(2, 1);

            encoder.EndRenderPass();

            var commands = encoder.Finish();

            Assert.Empty(backend.Events);
            device.Submit(commands);

            Assert.Equal(new[] { "begin:32:24", "clear", "texture:set", "draw:3:0", "viewport", "texture:set", "clear", "texture:null", "draw:2:1", "end" }, backend.Events);

            Assert.NotSame(backend.DrawVertices[0], backend.DrawVertices[1]);
            Assert.NotSame(backend.DrawPipelines[0], backend.DrawPipelines[1]);
            Assert.NotSame(backend.DrawIndices[0], backend.DrawIndices[1]);
            Assert.NotSame(backend.BoundTextures[0], backend.BoundTextures[1]);
            Assert.Equal(IndexFormat.UInt32, backend.LastIndexFormat);
            
            frame!.Present();
            int count = backend.Events.Count;
            
            Assert.Throws<InvalidOperationException>(() => device.Submit(commands));
            Assert.Equal(count, backend.Events.Count);
            Assert.Throws<InvalidOperationException>(() => encoder.BeginRenderPass(frame.ColorTarget));
        }

        [Fact]
        public void ForeignResourcesTargetsShadersAndCommandsAreRejected()
        {
            using GraphicsDevice device = new(new FakeBackend());
            using GraphicsDevice other = new(new FakeBackend());

            using var shader = other.CreateShaderProgram(Code, Code);
            using var pipeline = other.CreateGraphicsPipeline().WithShader(shader).WithLayout(Layout).Build();
            using var vertices = other.CreateBuffer<float>(BufferUsage.Vertex, [0]);
            using var indices = other.CreateBuffer<ushort>(BufferUsage.Index, [0]);
            using var texture = other.CreateTexture2D(1, 1, TextureFormat.R8);

            using var surface = MakeSurface(device, 1, 1);
            surface.TryAcquireFrame(out var frame);
            using var otherSurface = MakeSurface(other, 1, 1);
            otherSurface.TryAcquireFrame(out var otherFrame);
            var encoder = device.CreateCommandEncoder();
            Assert.Throws<ArgumentException>(() => encoder.BeginRenderPass(otherFrame!.ColorTarget));

            encoder.BeginRenderPass(frame!.ColorTarget);

            Assert.Throws<ArgumentException>(() => encoder.SetPipeline(pipeline));
            Assert.Throws<ArgumentException>(() => encoder.SetVertexBuffer(0, vertices));
            Assert.Throws<ArgumentException>(() => encoder.SetIndexBuffer(indices));
            Assert.Throws<ArgumentException>(() => encoder.SetTexture(0, texture));
            Assert.Throws<ArgumentException>(() => device.CreateGraphicsPipeline().WithShader(shader));

            encoder.EndRenderPass();
            Assert.Throws<ArgumentException>(() => other.Submit(encoder.Finish()));
        }

        [Fact]
        public void InvalidPassOrderAndIncompleteDrawAreRejected()
        {
            using GraphicsDevice device = new(new FakeBackend());
            using var surface = MakeSurface(device, 1, 1);
            surface.TryAcquireFrame(out var frame);

            var encoder = device.CreateCommandEncoder();
            Assert.Throws<InvalidOperationException>(() => encoder.Clear(0, 0, 0));
            encoder.BeginRenderPass(frame!.ColorTarget);
            Assert.Throws<InvalidOperationException>(() => encoder.DrawIndexed(1));
            Assert.Throws<InvalidOperationException>(() => encoder.Finish());
            Assert.Throws<InvalidOperationException>(() => encoder.BeginRenderPass(frame.ColorTarget));
            encoder.EndRenderPass();
            
            Assert.Throws<InvalidOperationException>(() => encoder.EndRenderPass());
            device.Submit(encoder.Finish());
            
            Assert.Throws<InvalidOperationException>(() => surface.TryAcquireFrame(out _));
        }

        [Fact]
        public void FailedExecutionCannotBeReplayed()
        {
            FakeBackend backend = new() { FailClear = true };
            using GraphicsDevice device = new(backend);
            using var surface = MakeSurface(device, 1, 1);
            surface.TryAcquireFrame(out var frame);

            var encoder = device.CreateCommandEncoder();

            encoder.BeginRenderPass(frame!.ColorTarget);
            encoder.Clear(0, 0, 0);

            encoder.EndRenderPass();
            var commands = encoder.Finish();

            Assert.Throws<InvalidOperationException>(() => device.Submit(commands));
            backend.FailClear = false;

            Assert.Throws<InvalidOperationException>(() => device.Submit(commands));
            Assert.Equal(new[] { "begin:1:1", "clear" }, backend.Events);
        }

        [Fact]
        public void DisposedResourcesRemainAvailableToRecordedWork()
        {
            FakeBackend backend = new();
            using GraphicsDevice device = new(backend);

            var texture = device.CreateTexture2D(1, 1, TextureFormat.R8);
            using var surface = MakeSurface(device, 1, 1);
            surface.TryAcquireFrame(out var frame);
            
            var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(frame!.ColorTarget);
            encoder.Clear(0, 0, 0);
            
            encoder.SetTexture(0, texture);
            
            encoder.EndRenderPass();
            var commands = encoder.Finish();
            
            texture.Dispose();
            
            device.Submit(commands);
            Assert.Contains("texture:set", backend.Events);
            device.Dispose();
            
            Assert.Throws<ObjectDisposedException>(() => device.CreateCommandEncoder());
        }
    }
}
