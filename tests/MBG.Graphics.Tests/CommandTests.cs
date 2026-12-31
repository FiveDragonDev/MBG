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

            public void ValidateAccess() { }

            public bool SupportsShaderFormat(ShaderCodeFormat format) => true;

            public IBufferBackend CreateBuffer<T>(BufferUsage usage, ReadOnlySpan<T> data) where T : unmanaged =>
                new FakeBuffer(usage, data.Length, Unsafe.SizeOf<T>());

            public ITexture2DBackend CreateTexture2D(int width, int height, TextureFormat format, ReadOnlySpan<byte> data,
                TextureFilter filter, TextureAddressMode addressMode) => new FakeTexture(width, height, format);

            public IShaderProgramBackend CreateShaderProgram(ShaderCode vertex, ShaderCode fragment) => new FakeShader();

            public IGraphicsPipelineBackend CreatePipeline(VertexLayout layout, IShaderProgramBackend shader,
                BlendState blendState, DepthState depthState) => new FakePipeline();

            public void BeginFrame(int width, int height) => Events.Add($"begin:{width}:{height}");
            public void EndFrame() => Events.Add("end");

            public void Clear(float red, float green, float blue, float alpha)
            {
                Events.Add("clear");
                if (FailClear) throw new InvalidOperationException("Injected execution failure.");
            }

            public void SetViewport(int x, int y, int width, int height) => Events.Add("viewport");
            public void SetTexture(int slot, ITexture2DBackend? texture) => Events.Add(texture is null ? "texture:null" : "texture:set");

            public void DrawIndexed(IGraphicsPipelineBackend pipeline, IBufferBackend vertices, IBufferBackend indices,
                int indexCount, int indexOffset, IndexFormat indexFormat)
            {
                Events.Add($"draw:{indexCount}:{indexOffset}");
                DrawVertices.Add(vertices);
                LastIndexFormat = indexFormat;
            }

            public void Present(PresentMode mode) => Events.Add("present");

            public void Dispose() { }
        }

        private sealed class FakeBuffer(BufferUsage usage, int count, int size) : IBufferBackend
        {
            public int ByteSize => count * size;
            public int ElementCount => count;
            public BufferUsage Usage => usage;

            public void Update<T>(ReadOnlySpan<T> data, int elementOffset = 0) where T : unmanaged { }

            public void Dispose() { }
        }
        private sealed class FakeTexture(int width, int height, TextureFormat format) : ITexture2DBackend
        {
            public int Width => width;
            public int Height => height;
            public TextureFormat Format => format;

            public void Update(ReadOnlySpan<byte> data, int x, int y, int width, int height) { }

            public void Dispose() { }
        }
        private sealed class FakeShader : IShaderProgramBackend
        {
            public void SetTextureSlot(string name, int slot) { }
            public void Dispose() { }
        }
        private sealed class FakePipeline : IGraphicsPipelineBackend
        {
            public void Dispose() { }
        }

        private static readonly ShaderCode Code = ShaderCode.FromSource(ShaderCodeFormat.Glsl, "fake");
        private static readonly VertexLayout Layout = VertexLayout.For<float>(new VertexAttribute(0, 0, VertexFormat.F32));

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
        public void DisposedResourcesAreCheckedBeforeAnyExecution()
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
            
            Assert.Throws<ObjectDisposedException>(() => device.Submit(commands));
            Assert.Empty(backend.Events);
            device.Dispose();
            
            Assert.Throws<ObjectDisposedException>(() => device.CreateCommandEncoder());
        }
    }
}
