using MBG.Core.Geometry;
using MBG.Core.Mathematics.Batch;
using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Resources;
using MBG.Engine.Runtime;
using MBG.Engine.Scheduling.Systems;
using MBG.Game.Base.Components;
using MBG.Game.Base.Systems;
using MBG.Game.Physics;
using MBG.Game.Physics.Components;
using MBG.Game.Physics.Components.Colliders;
using MBG.Graphics.Backend.OpenGL;
using MBG.Graphics.Devices;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Rendering;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Resources.Textures;
using MBG.Platform.Backend.GLFW.Windowing;
using MBG.Platform.Windowing;
using MBG.Rendering;
using MBG.Rendering.Drawables;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Demo
{
    internal sealed class DemoViewSystem : IFrameSystem
    {
        private const int MaxInstances = 128;

        private static readonly QueryDescription _renderables = QueryDescription.Create()
            .WithAll<Position>()
            .WithAll<BoxCollider>()
            .Build();

        public bool IsOpen => _window is null || _window.IsOpen;

        private IWindowSystem _windowSystem = null!;
        private IWindow _window = null!;

        private GraphicsDevice _device = null!;
        private PresentationSurface _surface = null!;

        private GeometryBuffer<Vertex2D> _geometryBuffer = null!;

        private Buffer<Matrix4x4> _ubo = null!;
        private readonly Matrix4x4[] _mvpScratch = new Matrix4x4[MaxInstances];

        private Sampler _sampler = null!;
        private Texture2D _texture = null!;

        private GraphicsPipeline _pipeline = null!;

        private Rectangle _rectangle;

        public void Initialize(in SystemInitializationContext ctx)
        {
            OpenGLBackend graphics = new(new()
            {
                RequestedVersion = new(3, 3),
                Profile = OpenGLProfile.Core,
            });

            _windowSystem = new GLFWWindowSystem();
            var glSystem = (IOpenGLWindowSystem)_windowSystem;

            _window = graphics.CreateWindow(glSystem, new()
            {
                Title = "MBG.Demo",
                Width = 800,
                Height = 600,
                Visible = true,
            });
            var glWindow = (IOpenGLWindow)_window;

            _device = graphics.CreateDevice(glWindow);
            _surface = graphics.CreateSurface(_device, glWindow);

            _geometryBuffer = new(_device, 4, 6);
            _ubo = _device.CreateBuffer<Matrix4x4>(BufferUsage.Uniform, MaxInstances, BufferUpdateHint.Streaming);

            _sampler = _device.CreateSampler(new() { Filter = TextureFilter.Nearest });

            var textureStream = ResourceLoader.Open(Assembly.GetExecutingAssembly(), "test.png");
            _texture = TextureLoader.FromStream(_device, textureStream);

            _rectangle = new(Vector2.Zero, Vector2.Zero);

            var vertexShader = ShaderCode.FromSource(ShaderCodeFormat.Glsl,
                $$"""
                #version 330 core

                layout(location = 0) in vec2 aPos;
                layout(location = 1) in vec2 aUv;

                layout(std140) uniform Transform { mat4x4 uMvps[{{MaxInstances}}]; };

                out vec2 vUv;

                void main() {
                    gl_Position = uMvps[gl_InstanceID] * vec4(aPos, 0, 1);
                    vUv = aUv;
                }
                """);
            var fragmentShader = ShaderCode.FromSource(ShaderCodeFormat.Glsl,
                """
                #version 330 core

                in vec2 vUv;

                uniform sampler2D uTexture;

                out vec4 FragColor;

                void main() {
                    FragColor = texture(uTexture, vUv);
                }
                """);

            _pipeline = _device.CreateGraphicsPipeline()
                .WithShaders(vertexShader, fragmentShader)
                .WithLayout(Vertex2D.Layout)
                .WithBindingLayout(new(
                    [new("uTexture", 0)],
                    [new("Transform", 0, MaxInstances * Unsafe.SizeOf<Matrix4x4>())]))
                .WithBlendState(BlendState.AlphaBlend)
                .WithDepthState(DepthState.Disabled)
                .Build();

            _rectangle.Position = Vector2.Zero;
            _rectangle.Size = Vector2.One;
            
            _geometryBuffer.Reserve(4, 6);
            
            var writer = _geometryBuffer.Writer;
            _rectangle.Write(ref writer);

            _geometryBuffer.Upload();
        }

        public void Frame(in FrameSystemContext ctx)
        {
            _windowSystem.ProcessEvents();

            _ = _window.PollEvents();

            if (!_window.IsOpen) return;

            if (!_surface.TryAcquireFrame(out var acquired))
            {
                _windowSystem.WaitEvents();
                return;
            }

            using var frame = acquired;

            using var encoder = _device.CreateCommandEncoder();

            encoder.BeginRenderPass(new RenderPassDescription(frame.ColorTarget)
            {
                ColorLoad = AttachmentLoadOperation.Clear,
                ClearColor = new(0, 0, 0, 1),
            });

            var (w, h) = (frame.ColorTarget.Width, frame.ColorTarget.Height);
            encoder.SetViewport(0, 0, w, h);

            const float ViewHeightUnits = 2;
            float aspect = (float)w / h;
            float viewWidthU = ViewHeightUnits * aspect;

            var projection = Matrix4x4.CreateOrthographic(viewWidthU, ViewHeightUnits, 0.1f, 100);

            encoder.SetPipeline(_pipeline);

            encoder.SetTexture(0, _texture);
            encoder.SetSampler(0, _sampler);

            encoder.SetUniformBuffer(0, _ubo);
            encoder.SetVertexBuffer(0, _geometryBuffer.VertexBuffer);
            encoder.SetIndexBuffer(_geometryBuffer.IndexBuffer);

            var alpha = ctx.Time.InterpolationWeight;

            int instanceCount = 0;

            foreach (var chunk in ctx.World.Query(_renderables))
            {
                if (instanceCount >= MaxInstances) break;

                var positions = chunk.Read<Position>();
                var colliders = chunk.Read<BoxCollider>();

                Span<Vec2Fix32> interpolatedPositions = stackalloc Vec2Fix32[chunk.Count];

                if (chunk.Has<PreviousPosition>())
                {
                    var previousPositions = chunk.Read<PreviousPosition>();
                    Vec2Fix32Batch.Lerp(MemoryMarshal.Cast<PreviousPosition, Vec2Fix32>(previousPositions),
                        MemoryMarshal.Cast<Position, Vec2Fix32>(positions), alpha, interpolatedPositions);
                }
                else MemoryMarshal.Cast<Position, Vec2Fix32>(positions).CopyTo(interpolatedPositions);

                for (int i = 0; i < chunk.Count && instanceCount < MaxInstances; i++)
                {
                    var box = colliders[i].ToWorld(interpolatedPositions[i]);
                    _rectangle.Position = box.Center.ToSystemVector2();
                    _rectangle.Size = box.Size.ToSystemVector2();

                    _mvpScratch[instanceCount++] = _rectangle.TransformMatrix * projection;
                }
            }

            if (instanceCount > 0)
            {
                encoder.UpdateBuffer(_ubo, _mvpScratch.AsSpan(0, instanceCount));
                encoder.DrawIndexedInstanced(_geometryBuffer.IndicesCount, instanceCount);
            }

            encoder.EndRenderPass();

            using (var commands = encoder.Finish())
                _device.Submit(commands);

            frame.Present(PresentMode.VSync);
        }

        public void Dispose()
        {
            _ubo.Dispose();
            _geometryBuffer.Dispose();

            _texture.Dispose();
            _sampler.Dispose();

            _pipeline.Dispose();

            _surface.Dispose();
            _device.Dispose();

            _window.Dispose();
            _windowSystem.Dispose();
        }
    }

    internal static class Program
    {
        private static int Main(string[] args)
        {
            const int TickRate = 20;

            World world = new();
            var view = new DemoViewSystem();
            var hostBuilder = SimulationHost.CreateBuilder()
                .WithWorld(world)
                .WithTickRate(TickRate)
                .AddSystem(view)
                .AddSystem(new SnapshotPositionSystem())
                .AddPhysics(new(0, -1));

            for (int i = 0; i < 3; i++)
            {
                Vec2Fix32 entPos = new((Fixed32)(0.5f * (i - 1)), 0);
                var e = world.Create(
                    new Position(entPos),
                    new PreviousPosition(entPos),
                    new Velocity(new(0, (Fixed32)(i * 0.25f + 0.5f)))
                    );

                world.Add(e, new BoxCollider(AABB2.FromCenterSize(Vec2Fix32.Zero, new((Fixed32)0.2))));
                world.AddTag<RigidbodyTag>(e);
            }

            world.Create(new Position(new(0, (Fixed32)(-0.9))), new BoxCollider(AABB2.FromCenterSize(Vec2Fix32.Zero, new((Fixed32)1.5, (Fixed32)0.2))));

            using var host = hostBuilder.Build();
            host.Initialize();

            using ManualResetEventSlim stop = new(false);
            Console.CancelKeyPress += OnCancel;

            try
            {
                while (!stop.IsSet && view.IsOpen)
                {
                    host.Update();
                    stop.Wait(2);
                }
            }
            finally
            {
                Console.CancelKeyPress -= OnCancel;
            }

            return 0;

            void OnCancel(object? _, ConsoleCancelEventArgs e)
            {
                e.Cancel = true;
                stop.Set();
            }
        }
    }
}
