using MBG.Core.Geometry;
using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Resources;
using MBG.Engine.Runtime;
using MBG.Engine.Scheduling.Systems;
using MBG.Game.Base.Components;
using MBG.Game.Physics;
using MBG.Game.Physics.Components;
using MBG.Game.Physics.Components.Colliders;
using MBG.Graphics;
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

namespace MBG.Demo
{
    internal sealed class DemoViewSystem : ITickSystem, IFrameSystem
    {
        private struct UniformTransform
        {
            public Matrix4x4 Mvp;
        }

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

        private Buffer<UniformTransform> _ubo = null!;
        private UniformTransform _uboScratch;

        private Sampler _sampler = null!;
        private Texture2D _texture = null!;

        private GraphicsPipeline _pipeline = null!;

        private Rectangle _rectangle;

        private readonly Dictionary<EntityHandle, Vec2Fix32> _previousPositions = [];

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
            _ubo = _device.CreateBuffer<UniformTransform>(BufferUsage.Uniform, 1, BufferUpdateHint.Streaming);

            _sampler = _device.CreateSampler(new() { Filter = TextureFilter.Nearest });

            var textureStream = ResourceLoader.Open(Assembly.GetExecutingAssembly(), "test.png");
            _texture = TextureLoader.FromStream(_device, textureStream);

            _rectangle = new(Vector2.Zero, new(0.2f));

            var vertexShader = ShaderCode.FromSource(ShaderCodeFormat.Glsl,
                """
                #version 330 core

                layout(location = 0) in vec2 aPos;
                layout(location = 1) in vec2 aUv;

                layout(std140) uniform Transform { mat4x4 uMvp; };

                out vec2 vUv;

                void main() {
                    gl_Position = uMvp * vec4(aPos, 0, 1);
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
                .WithBindingLayout(new([new("uTexture", 0)], [new("Transform", 0, Unsafe.SizeOf<UniformTransform>())]))
                .WithBlendState(BlendState.AlphaBlend)
                .WithDepthState(DepthState.Disabled)
                .Build();
        }

        public void Tick(in TickSystemContext ctx)
        {
            _previousPositions.Clear();
            foreach (var chunk in ctx.World.Query(_renderables))
            {
                var entities = chunk.Entities;
                var positions = chunk.Read<Position>();

                for (int i = 0; i < chunk.Count; i++)
                    _previousPositions[entities[i]] = positions[i].Value;
            }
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

            foreach (var chunk in ctx.World.Query(_renderables))
            {
                var entities = chunk.Entities;
                var positions = chunk.Read<Position>();
                var colliders = chunk.Read<BoxCollider>();

                for (int i = 0; i < chunk.Count; i++)
                {
                    var current = positions[i].Value;
                    var previous = _previousPositions.TryGetValue(entities[i], out var prev) ? prev : current;
                    var interpolated = Vec2Fix32.Lerp(previous, current, alpha);

                    _rectangle.Position = (colliders[i].Box.Center + interpolated).ToSystemVector2();
                    _rectangle.Size = colliders[i].Box.Size.ToSystemVector2();

                    _geometryBuffer.Reserve(4, 6);
                    var writer = _geometryBuffer.Writer;
                    _rectangle.Write(ref writer);
                    if (_geometryBuffer.IndicesCount == 0) continue;

                    _uboScratch.Mvp = _rectangle.TransformMatrix * projection;

                    encoder.UpdateBuffer(_ubo, [_uboScratch]);
                    _geometryBuffer.Upload();

                    encoder.DrawIndexed(_geometryBuffer.IndicesCount);
                    _geometryBuffer.Reset();
                }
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
                .AddPhysics(new(0, -1));

            for (int i = 0; i < 3; i++)
            {
                var e = world.Create(
                    new Position(new((Fixed32)(0.5f * (i - 1)), 0)),
                    new Velocity(new(0, (Fixed32)(i * 0.25f + 0.5f))),
                    new RigidbodyTag());

                world.Add(e, new BoxCollider(AABB2.FromCenterSize(Vec2Fix32.Zero, new((Fixed32)0.2))));
                    // Circle.FromCenterRadius(Vec2Fix32.Zero, (Fixed32)0.1)));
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
