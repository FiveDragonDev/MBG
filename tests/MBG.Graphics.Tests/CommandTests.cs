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
            public bool DelayRetirement { get; set; }
            public bool FailDispose { get; set; }
            public bool FailRetirement { get; set; }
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
                foreach (var callback in callbacks) callback();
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
            public void SetTextureSlot(string name, int slot) { }
        }
        private sealed class FakePipeline(FakeShader shader) : FakeResource, IGraphicsPipelineBackend
        {
            public void CheckDependencies() { CheckAlive(); shader.CheckAlive(); }
        }

        private static readonly ShaderCode Code = ShaderCode.FromSource(ShaderCodeFormat.Glsl, "fake");
        private static readonly VertexLayout Layout = VertexLayout.For<float>(new VertexAttribute(0, 0, VertexFormat.F32));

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
            device.PresentationTarget.Resize(1, 1);
            using var pipeline = device.CreateGraphicsPipeline().WithVertexShader(Code).WithFragmentShader(Code).WithLayout(Layout).Build();
            using var vertices = device.CreateBuffer<float>(BufferUsage.Vertex, 2, BufferUpdateHint.Streaming);
            using var indices = device.CreateBuffer<ushort>(BufferUsage.Index, [0]);
            using var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(device.PresentationTarget);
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
            device.PresentationTarget.Resize(2, 2);
            using var texture = device.CreateTexture2D(new Texture2DDescription(3, 2, TextureFormat.RGB8));
            using var nearest = device.CreateSampler(new() { Filter = TextureFilter.Nearest });
            using var linear = device.CreateSampler();
            using var encoder = device.CreateCommandEncoder();
            byte[] pixels = [1, 2, 3, 4, 5, 6];
            texture.Update(pixels, 1, 0, 1, 2);
            encoder.UpdateTexture(texture, pixels, 2, 0, 1, 2);
            pixels[0] = 99;
            encoder.BeginRenderPass(device.PresentationTarget);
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
            device.PresentationTarget.Resize(1, 1);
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
                encoder.BeginRenderPass(device.PresentationTarget);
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
            var backend = new FakeBackend { Information = new("fake", "1", "1", "", "", 8, 2, 4, GraphicsFeatures.None) };
            using var device = new GraphicsDevice(backend);
            device.PresentationTarget.Resize(1, 1);
            using var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(device.PresentationTarget);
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
            device.PresentationTarget.Resize(7, 9);
            var oldTexture = device.CreateTexture2D(1, 1, TextureFormat.R8);
            using var oldEncoder = device.CreateCommandEncoder();
            oldEncoder.BeginRenderPass(device.PresentationTarget);
            oldEncoder.SetTexture(0, oldTexture);
            oldEncoder.EndRenderPass();
            using var oldCommands = oldEncoder.Finish();
            oldTexture.Dispose();

            for (int pass = 0; pass < 3; pass++)
            {
                var texture = device.CreateTexture2D(1, 1, TextureFormat.R8);
                using var encoder = device.CreateCommandEncoder();
                encoder.BeginRenderPass(device.PresentationTarget);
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
            device.PresentationTarget.Present();

            // Reuse CPU command arrays while old native retention is still outstanding.
            using var next = device.CreateCommandEncoder();
            next.BeginRenderPass(device.PresentationTarget);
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
            device.PresentationTarget.Resize(1, 1);
            var texture = device.CreateTexture2D(1, 1, TextureFormat.R8);
            using var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(device.PresentationTarget);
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
            device.PresentationTarget.Resize(1, 1);
            using var encoder = device.CreateCommandEncoder();
            encoder.BeginRenderPass(device.PresentationTarget);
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
            device.PresentationTarget.Resize(1, 1);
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
                encoder.BeginRenderPass(device.PresentationTarget);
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
            using var secondPipeline = device.CreateGraphicsPipeline().WithShader(shader).WithLayout(Layout).Build();
            using var secondIndices = device.CreateBuffer<uint>(BufferUsage.Index, [2, 1, 0]);
            using var secondTexture = device.CreateTexture2D(1, 1, TextureFormat.R8);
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
            encoder.SetPipeline(secondPipeline);
            encoder.SetIndexBuffer(secondIndices);
            encoder.SetTexture(0, secondTexture);
            encoder.Clear(1, 0, 0);
            encoder.SetTexture(0, null);

            encoder.DrawIndexed(2, 1);

            encoder.EndRenderPass();

            var commands = encoder.Finish();

            Assert.Empty(backend.Events);
            device.PresentationTarget.Resize(64, 48);
            device.Submit(commands);

            Assert.Equal(new[] { "begin:32:24", "clear", "texture:set", "draw:3:0", "viewport", "texture:set", "clear", "texture:null", "draw:2:1", "end" }, backend.Events);

            Assert.NotSame(backend.DrawVertices[0], backend.DrawVertices[1]);
            Assert.NotSame(backend.DrawPipelines[0], backend.DrawPipelines[1]);
            Assert.NotSame(backend.DrawIndices[0], backend.DrawIndices[1]);
            Assert.NotSame(backend.BoundTextures[0], backend.BoundTextures[1]);
            Assert.Equal(IndexFormat.UInt32, backend.LastIndexFormat);
            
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
