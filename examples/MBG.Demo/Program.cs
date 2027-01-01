using MBG.Core.Geometry;
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Runtime;
using MBG.Engine.Scheduling.Systems;
using MBG.Game.Base.Components;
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
using MBG.Graphics.Resources.Vertices;
using MBG.Platform.Backend.GLFW.Windowing;
using MBG.Platform.Windowing;
using System.Numerics;
using System.Runtime.InteropServices;

namespace MBG.Demo
{
    internal sealed class DemoViewSystem : IFrameSystem
    {
        private static readonly QueryDescription _moving = QueryDescription.Create()
            .WithAll<Position>()
            .WithAll<Velocity>()
            .Build();

        public bool IsOpen => _window is null || _window.IsOpen;

        private IWindowSystem _windowSystem = null!;
        private IWindow _window = null!;

        private GraphicsDevice _device = null!;
        private PresentationSurface _surface = null!;

        private readonly Vertex[] _vertices = [
            new(new(-0.5f, -0.5f), new(0, 0)),
            new(new(0.5f, -0.5f), new(1, 0)),
            new(new(0.5f, 0.5f), new(1, 1)),
            new(new(-0.5f, 0.5f), new(0, 1)),
        ];
        private readonly uint[] _indices = [0, 1, 2, 0, 2, 3];

        private Buffer<Vertex> _vbo = null!;
        private Buffer<uint> _ebo = null!;

        private Sampler _sampler = null!;
        private Texture2D _texture = null!;

        private GraphicsPipeline _pipeline = null!;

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

            _vbo = _device.CreateBuffer<Vertex>(BufferUsage.Vertex, _vertices.Length, BufferUpdateHint.Streaming);
            _vbo.Update(_vertices);

            _ebo = _device.CreateBuffer(BufferUsage.Index, _indices, BufferUpdateHint.Static);

            _sampler = _device.CreateSampler(new() { Filter = TextureFilter.Nearest });
            _texture = _device.CreateTexture2D(new(2, 2, TextureFormat.RGB8), [
                11, 11, 11,
                196, 4, 2,
                16, 196, 32,
                16, 80, 255,
            ]);

            var vertexShader = ShaderCode.FromSource(ShaderCodeFormat.Glsl,
                """
                #version 330 core
                
                layout(location = 0) in vec2 aPos;
                layout(location = 1) in vec2 aUv;
                
                out vec2 vUv;
                
                void main() {
                    mat2 transform = mat2(0.2, 0, 0, 0.2);

                    gl_Position = vec4(transform * aPos, 0, 1);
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
                .WithLayout(Vertex.Layout)
                .WithBindingLayout(new(new TextureBinding("uTexture", 0)))
                .WithBlendState(BlendState.AlphaBlend)
                .WithDepthState(DepthState.Disabled)
                .Build();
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
                ClearColor = new(0, 0, 0, 1)
            });
            encoder.SetPipeline(_pipeline);

            encoder.SetTexture(0, _texture);
            encoder.SetSampler(0, _sampler);

            Position? pos = null;
            foreach (var chunk in ctx.World.Query(_moving))
            {
                if (chunk.Count == 0) continue;

                pos = chunk.Read<Position>()[0];
                break;
            }

            if (pos.HasValue)
            {
                var vec = pos.Value.Value.ToSystemVector2();
                
                _vertices[0].Position = vec + new Vector2(-0.5f, -0.5f);
                _vertices[1].Position = vec + new Vector2(0.5f, -0.5f);
                _vertices[2].Position = vec + new Vector2(0.5f, 0.5f);
                _vertices[3].Position = vec + new Vector2(-0.5f, 0.5f);

                encoder.UpdateBuffer(_vbo, _vertices);
            }

            encoder.SetVertexBuffer(0, _vbo);
            encoder.SetIndexBuffer(_ebo);

            encoder.DrawIndexed(_indices.Length);

            encoder.EndRenderPass();

            using (var commands = encoder.Finish())
                _device.Submit(commands);

            frame.Present(PresentMode.VSync);
        }

        public void Dispose()
        {
            _ebo.Dispose();
            _vbo.Dispose();

            _texture.Dispose();
            _sampler.Dispose();

            _pipeline.Dispose();

            _surface.Dispose();
            _device.Dispose();

            _window.Dispose();
            _windowSystem.Dispose();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Vertex(Vector2 pos, Vector2 uv)
    {
        public static readonly VertexLayout Layout = VertexLayout.For<Vertex>(0,
            new(0, (int)Marshal.OffsetOf<Vertex>(nameof(Position)), VertexFormat.F32x2),
            new(1, (int)Marshal.OffsetOf<Vertex>(nameof(UV)), VertexFormat.F32x2));

        public Vector2 Position = pos;
        public Vector2 UV = uv;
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
                .AddPhysics(new(0, -10))
                .AddSystem(view);

            var e = world.Create(new Position(), new Velocity(), new RigidbodyTag());
            world.Add(e, new CircleCollider(Circle.Unit));

            using var host = hostBuilder.Build();
            host.Initialize();

            using ManualResetEventSlim stop = new(false);
            Console.CancelKeyPress += OnCancel;

            try
            {
                while (!stop.IsSet && view.IsOpen)
                {
                    host.Update();
                    stop.Wait(1);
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
