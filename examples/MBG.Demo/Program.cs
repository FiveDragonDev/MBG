using MBG.Engine.Ecs.Queries;
using MBG.Engine.Scheduling.Systems;
using MBG.Game.Base.Components;
using MBG.Game.Physics.Components;
using MBG.Graphics.Backend.OpenGL.Devices;
using MBG.Graphics.Devices;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Vertices;
using MBG.Graphics.Resources.Shaders;
using MBG.Platform.Windows;
using MBG.Platform.Windows.GLFWBackend;
using System.Numerics;
using System.Runtime.InteropServices;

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
    internal readonly struct Vertex(Vector2 pos)
    {
        public static readonly VertexLayout Layout = VertexLayout.For<Vertex>(
            new VertexAttribute(0, (int)Marshal.OffsetOf<Vertex>(nameof(Position)), VertexFormat.F32x2));
        
        public readonly Vector2 Position = pos;
    }

    internal static class Program
    {
        private static int Main(string[] args)
        {
            using IWindowSystem windowSystem = new GLFWWindowSystem(GLGraphicsDevice.ConfigureWindow);
            using var window = windowSystem.CreateWindow(new WindowCreateInfo()
            {
                Title = "MBG.Demo",
                Width = 800,
                Height = 600,
                Visible = true,
            });

            using GraphicsDevice device = GLGraphicsDevice.CreateGLDevice(window);

            Vertex[] vertices =
            [
                new(new(-0.6f, -0.5f)),
                new(new(0.6f, -0.5f)),
                new(new(0, 0.6f)),
            ];
            uint[] indices = [0, 1, 2];

            using var vbo = device.CreateBuffer(BufferUsage.Vertex, vertices);
            using var ebo = device.CreateBuffer(BufferUsage.Index, indices);

            var vertexShader = ShaderCode.FromSource(ShaderCodeFormat.Glsl,
                """
                #version 330 core

                layout(location = 0) in vec2 aPos;

                out vec2 vFragPos;

                void main() {
                    gl_Position = vec4(aPos, 0, 1);
                    vFragPos = aPos;
                }
                """);
            var fragmentShader = ShaderCode.FromSource(ShaderCodeFormat.Glsl,
                """
                #version 330 core

                in vec2 vFragPos;

                out vec4 FragColor;

                void main() {
                    FragColor = vec4(abs(vFragPos), 0, 1);
                }
                """);

            using var pipeline = device.CreateGraphicsPipeline()
                .WithVertexShader(vertexShader)
                .WithFragmentShader(fragmentShader)
                .WithLayout(Vertex.Layout)
                .WithBlendState(BlendState.AlphaBlend)
                .WithDepthState(DepthState.Disabled)
                .Build();

            while (true)
            {
                windowSystem.ProcessEvents();

                foreach (var e in window.PollEvents()) Console.WriteLine(e.Type);
                if (!window.IsOpen) break;

                int width = window.FramebufferWidth, height = window.FramebufferHeight;
                if (width == 0 || height == 0)
                {
                    windowSystem.WaitEvents();
                    continue;
                }

                var renderTarget = device.PresentationTarget;
                renderTarget.Resize(width, height);

                var encoder = device.CreateCommandEncoder();

                encoder.BeginRenderPass(renderTarget);
                encoder.Clear(0.01f, 0.02f, 0.04f);
                encoder.SetPipeline(pipeline);
                
                encoder.SetVertexBuffer(0, vbo);
                encoder.SetIndexBuffer(ebo);
                
                encoder.DrawIndexed(indices.Length);
                encoder.EndRenderPass();

                device.Submit(encoder.Finish());

                renderTarget.Present(PresentMode.VSync);
            }

            return 0;
        }
    }
}
