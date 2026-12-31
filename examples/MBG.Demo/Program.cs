using MBG.Engine.Ecs.Queries;
using MBG.Engine.Scheduling.Systems;
using MBG.Game.Base.Components;
using MBG.Game.Physics.Components;
using MBG.Graphics.Backend.OpenGL;
using MBG.Graphics.Devices;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Vertices;
using MBG.Graphics.Resources.Shaders;
using MBG.Platform.Windowing;
using System.Numerics;
using System.Runtime.InteropServices;
using MBG.Graphics.Resources.Textures;
using MBG.Graphics.Rendering;

namespace MBG.Demo
{
    internal sealed class DemoViewSystem : IFrameSystem
    {
        private static readonly QueryDescription Moving = QueryDescription.Create()
            .WithAll<Position>()
            .WithAll<Velocity>()
            .Build();

        public void Frame(in FrameSystemContext ctx)
        {
            var t = ctx.Time.SimulationTime.Elapsed;

            foreach (var c in ctx.World.Query(Moving))
            {
                var e = c.Entities;
                var p = c.Read<Position>();
                var v = c.Read<Velocity>();

                for (int i = 0; i < c.Count; i++)
                    Console.WriteLine($"{e[i]} | {p[i].Value.ToString("F3")} m | {v[i].Value.ToString("F3")} m/s | {t:F2} s ({ctx.Time.SimulationTime.Tick} tick)");
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal readonly struct Vertex(Vector2 pos, Vector2 uv)
    {
        public static readonly VertexLayout Layout = VertexLayout.For<Vertex>(0,
            new(0, (int)Marshal.OffsetOf<Vertex>(nameof(Position)), VertexFormat.F32x2),
            new(1, (int)Marshal.OffsetOf<Vertex>(nameof(UV)), VertexFormat.F32x2));

        public readonly Vector2 Position = pos;
        public readonly Vector2 UV = uv;
    }

    internal static class Program
    {
        private static int Main(string[] args)
        {
            OpenGLBackend graphics = new(new OpenGLOptions
            {
                RequestedVersion = new(3, 3),
                Profile = OpenGLProfile.Core,
            });

            using var windowSystem = graphics.CreateWindowSystem();
            using var window = windowSystem.CreateWindow(new WindowCreateInfo()
            {
                Title = "MBG.Demo",
                Width = 800,
                Height = 600,
                Visible = true,
            });

            using GraphicsDevice device = graphics.CreateDevice(window);
            using var surface = graphics.CreateSurface(device, window);
            using var offscreen = device.CreateTexture2D(new Texture2DDescription(256, 256, TextureFormat.RGBA8)
            {
                Usage = TextureUsage.RenderTarget | TextureUsage.Sampled
            });

            Vertex[] vertices = [
                new(new(-0.5f, -0.5f), new(0, 0)),
                new(new(0.5f, -0.5f), new(1, 0)),
                new(new(0.5f, 0.5f), new(1, 1)),
                new(new(-0.5f, 0.5f), new(0, 1)),
            ];

            uint[] indices = [0, 1, 2, 0, 2, 3];

            using var vbo = device.CreateBuffer<Vertex>(BufferUsage.Vertex, vertices.Length, BufferUpdateHint.Streaming);
            vbo.Update(vertices); // Immediate initialization outside recording.
            using var ebo = device.CreateBuffer(BufferUsage.Index, indices, BufferUpdateHint.Static);

            using var sampler = device.CreateSampler(new() { Filter = TextureFilter.Nearest });
            using var texture = device.CreateTexture2D(new Texture2DDescription(2, 2, TextureFormat.RGB8), [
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
                    gl_Position = vec4(mat2(1, 0, 0.5, 1) * aPos, 0, 1);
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

            using var pipeline = device.CreateGraphicsPipeline()
                .WithShaders(vertexShader, fragmentShader)
                .WithLayout(Vertex.Layout)
                .WithBindingLayout(new PipelineLayout(new TextureBinding("uTexture", 0)))
                .WithBlendState(BlendState.AlphaBlend)
                .WithDepthState(DepthState.Disabled)
                .Build();

            while (true)
            {
                windowSystem.ProcessEvents();

                _ = window.PollEvents();
                if (!window.IsOpen) break;

                if (!surface.TryAcquireFrame(out var acquired))
                {
                    windowSystem.WaitEvents();
                    continue;
                }

                using var frame = acquired;

                using var encoder = device.CreateCommandEncoder();

                encoder.BeginRenderPass(new RenderPassDescription(offscreen)
                {
                    ColorLoad = AttachmentLoadOperation.Clear,
                    ClearColor = new(1, 1, 1, 1)
                });
                encoder.SetPipeline(pipeline);

                encoder.SetTexture(0, texture);
                encoder.SetSampler(0, sampler);

                float shift = 0.1f * MathF.Sin((float)Environment.TickCount64 / 1000);
                vertices[0] = new(new(-0.5f + shift, -0.5f), new(0, 0));
                encoder.UpdateBuffer(vbo, vertices);

                encoder.SetVertexBuffer(0, vbo);
                encoder.SetIndexBuffer(ebo);

                encoder.DrawIndexed(indices.Length);
                encoder.EndRenderPass();

                encoder.BeginRenderPass(new RenderPassDescription(frame.ColorTarget)
                {
                    ColorLoad = AttachmentLoadOperation.Clear,
                    ClearColor = new(0, 0, 0, 1)
                });
                encoder.SetPipeline(pipeline);
                encoder.SetTexture(0, offscreen);
                encoder.SetSampler(0, sampler);
                encoder.SetVertexBuffer(0, vbo);
                encoder.SetIndexBuffer(ebo);
                encoder.DrawIndexed(indices.Length);
                encoder.EndRenderPass();

                using (var commands = encoder.Finish())
                    device.Submit(commands);

                frame.Present(PresentMode.VSync);
            }

            return 0;
        }
    }
}
