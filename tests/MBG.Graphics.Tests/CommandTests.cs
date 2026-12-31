using System.Runtime.CompilerServices;
using MBG.Graphics.Commands;
using MBG.Graphics.Devices;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Resources.Textures;
using MBG.Graphics.Resources.Vertices;
using Xunit;

namespace MBG.Graphics.Tests
{
    public sealed class CommandTests
    {
        private sealed class FakeBackend : IGraphicsDeviceBackend, IRenderCommandBackend
        {
            public IRenderCommandBackend Commands => this;

            public List<string> Events { get; } = [];
            public List<IBufferBackend> DrawVertices { get; } = [];
            public IndexFormat LastIndexFormat { get; private set; }

            public bool FailClear { get; set; }
            public bool DelayRetirement { get; set; }
            public bool FailDispose { get; set; }
            public List<FakeResource> Resources { get; } = [];
            public bool Disposed { get; private set; }

            private readonly List<Action> _retirements = [];
            
            public void RetireSubmission(Action release)
            {
                if (DelayRetirement) _retirements.Add(release);
                else release();
            }
            public void WaitIdle()
            {
                Events.Add("idle");
                var callbacks = _retirements.ToArray();
                _retirements.Clear();
                foreach (var callback in callbacks) callback();
            }

            public void ValidateAccess() { }

            public bool SupportsShaderFormat(ShaderCodeFormat format) => true;

            public IBufferBackend CreateBuffer<T>(BufferUsage usage, ReadOnlySpan<T> data) where T : unmanaged =>
                Track(new FakeBuffer(usage, data.Length, Unsafe.SizeOf<T>()));

            public ITexture2DBackend CreateTexture2D(int width, int height, TextureFormat format, ReadOnlySpan<byte> data,
                TextureFilter filter, TextureAddressMode addressMode) => Track(new FakeTexture(width, height, format));

            public IShaderProgramBackend CreateShaderProgram(ShaderCode vertex, ShaderCode fragment) => Track(new FakeShader());

            public IGraphicsPipelineBackend CreatePipeline(VertexLayout layout, IShaderProgramBackend shader,
                BlendState blendState, DepthState depthState) => Track(new FakePipeline((FakeShader)shader));

            public void BeginFrame(int width, int height) => Events.Add($"begin:{width}:{height}");
            public void EndFrame() => Events.Add("end");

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
            }

            public void DrawIndexed(IGraphicsPipelineBackend pipeline, IBufferBackend vertices, IBufferBackend indices,
                int indexCount, int indexOffset, IndexFormat indexFormat)
            {
                ((FakePipeline)pipeline).CheckDependencies();
                ((FakeResource)vertices).CheckAlive();
                ((FakeResource)indices).CheckAlive();
                Events.Add($"draw:{indexCount}:{indexOffset}");
                DrawVertices.Add(vertices);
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

        private sealed class FakeBuffer(BufferUsage usage, int count, int size) : FakeResource, IBufferBackend
        {
            public int ByteSize => count * size;
            public int ElementCount => count;
            public BufferUsage Usage => usage;

            public void Update<T>(ReadOnlySpan<T> data, int elementOffset = 0) where T : unmanaged { }

        }
        private sealed class FakeTexture(int width, int height, TextureFormat format) : FakeResource, ITexture2DBackend
        {
            public int Width => width;
            public int Height => height;
            public TextureFormat Format => format;

            public void Update(ReadOnlySpan<byte> data, int x, int y, int width, int height) { }

        }
        private sealed class FakeShader : FakeResource, IShaderProgramBackend
        {
            public void SetTextureSlot(string name, int slot) { }
        }
        private sealed class FakePipeline(FakeShader shader) : FakeResource, IGraphicsPipelineBackend
        {
            public void CheckDependencies() { CheckAlive(); shader.CheckAlive(); }
        }

        private static readonly ShaderCode Code = ShaderCode.FromSource(ShaderCodeFormat.Glsl, "fake");
        private static readonly VertexLayout Layout = VertexLayout.For<float>(new VertexAttribute(0, 0, VertexFormat.F32));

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
            device.PresentationTarget.Resize(1, 1);
            using var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(device.PresentationTarget);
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
            Assert.Throws<ObjectDisposedException>(() => shader.SetTextureSlot("image", 0));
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
            device.PresentationTarget.Resize(1, 1);
            var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(device.PresentationTarget);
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
            shader.SetTextureSlot("image", 0); // First pipeline did not take caller ownership.
            shader.Dispose();
            second.SetTextureSlot("image", 0);
            ((FakePipeline)backend.Resources[2]).CheckDependencies();
            Assert.Equal(0, backend.Resources[0].Deletions);
            using (var vertices = device.CreateBuffer<float>(BufferUsage.Vertex, [0]))
            using (var indices = device.CreateBuffer<ushort>(BufferUsage.Index, [0]))
            using (var encoder = device.CreateCommandEncoder())
            {
                device.PresentationTarget.Resize(1, 1);
                encoder.BeginRenderPass(device.PresentationTarget);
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
            temporary.SetTextureSlot("image", 0);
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
            device.PresentationTarget.Resize(1, 1);
            var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(device.PresentationTarget);
            encoder.SetTexture(0, texture);
            encoder.SetPipeline(pipeline);
            var finished = device.CreateCommandEncoder();
            finished.BeginRenderPass(device.PresentationTarget);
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
            Assert.Throws<ObjectDisposedException>(() => pipeline.SetTextureSlot("image", 0));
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
            device.PresentationTarget.Resize(1, 1);
            using var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(device.PresentationTarget);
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
        public void SubmissionPreflightFailureDoesNotConsumeRecordedWork()
        {
            var backend = new FakeBackend();
            using var device = new GraphicsDevice(backend);
            device.PresentationTarget.Resize(1, 1);
            using var first = device.CreateCommandEncoder();
            first.BeginRenderPass(device.PresentationTarget);
            first.EndRenderPass();
            using var firstCommands = first.Finish();
            device.Submit(firstCommands);
            using var second = device.CreateCommandEncoder();
            var texture = device.CreateTexture2D(1, 1, TextureFormat.R8);
            second.BeginRenderPass(device.PresentationTarget);
            second.SetTexture(0, texture);
            second.EndRenderPass();
            using var commands = second.Finish();
            texture.Dispose();
            Assert.Throws<InvalidOperationException>(() => device.Submit(commands));
            Assert.Equal(0, backend.Resources[0].Deletions);
            device.PresentationTarget.Present();
            device.Submit(commands);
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
            using var second = device.CreateBuffer<float>(BufferUsage.Vertex, [2, 1, 0]);
            using var indices = device.CreateBuffer<ushort>(BufferUsage.Index, [0, 1, 2]);
            using var texture = device.CreateTexture2D(1, 1, TextureFormat.RGBA8);

            device.PresentationTarget.Resize(32, 24);

            var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(device.PresentationTarget);
            encoder.Clear(0, 0, 0);
            encoder.SetPipeline(pipeline);

            encoder.SetVertexBuffer(0, first);
            encoder.SetIndexBuffer(indices);
            encoder.SetTexture(0, texture);

            encoder.DrawIndexed(3);

            encoder.SetViewport(1, 2, 3, 4);
            encoder.SetVertexBuffer(0, second);
            encoder.SetTexture(0, null);

            encoder.DrawIndexed(2, 1);

            encoder.EndRenderPass();

            var commands = encoder.Finish();

            Assert.Empty(backend.Events);
            device.PresentationTarget.Resize(64, 48);
            device.Submit(commands);

            Assert.Equal(new[] { "begin:32:24", "clear", "texture:set", "draw:3:0", "viewport", "texture:null", "draw:2:1", "end" }, backend.Events);

            Assert.NotSame(backend.DrawVertices[0], backend.DrawVertices[1]);
            Assert.Equal(IndexFormat.UInt16, backend.LastIndexFormat);
            
            device.PresentationTarget.Present();
            int count = backend.Events.Count;
            
            Assert.Throws<InvalidOperationException>(() => device.Submit(commands));
            Assert.Equal(count, backend.Events.Count);
            Assert.Throws<InvalidOperationException>(() => encoder.BeginRenderPass(device.PresentationTarget));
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

            device.PresentationTarget.Resize(1, 1);
            other.PresentationTarget.Resize(1, 1);
            var encoder = device.CreateCommandEncoder();
            Assert.Throws<ArgumentException>(() => encoder.BeginRenderPass(other.PresentationTarget));

            encoder.BeginRenderPass(device.PresentationTarget);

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
            device.PresentationTarget.Resize(1, 1);

            var encoder = device.CreateCommandEncoder();
            Assert.Throws<InvalidOperationException>(() => encoder.Clear(0, 0, 0));
            Assert.Throws<InvalidOperationException>(() => encoder.Finish());
            
            encoder.BeginRenderPass(device.PresentationTarget);
            Assert.Throws<InvalidOperationException>(() => encoder.DrawIndexed(1));
            Assert.Throws<InvalidOperationException>(() => encoder.Finish());
            Assert.Throws<InvalidOperationException>(() => encoder.BeginRenderPass(device.PresentationTarget));
            encoder.EndRenderPass();
            
            Assert.Throws<InvalidOperationException>(() => encoder.EndRenderPass());
            device.Submit(encoder.Finish());
            
            Assert.Throws<ArgumentOutOfRangeException>(() => device.PresentationTarget.Resize(0, 1));
        }

        [Fact]
        public void FailedExecutionCannotBeReplayed()
        {
            FakeBackend backend = new() { FailClear = true };
            using GraphicsDevice device = new(backend);
            device.PresentationTarget.Resize(1, 1);

            var encoder = device.CreateCommandEncoder();

            encoder.BeginRenderPass(device.PresentationTarget);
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
            device.PresentationTarget.Resize(1, 1);
            
            var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(device.PresentationTarget);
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
