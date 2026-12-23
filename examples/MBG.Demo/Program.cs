using MBG.Core.Geometry;
using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Runtime;
using MBG.Engine.Scheduling.Systems;
using MBG.Game.Base.Components;
using MBG.Game.Physics;
using MBG.Game.Physics.Components;
using MBG.Game.Physics.Components.Colliders;

namespace MBG.Demo
{
    internal sealed class DemoViewSystem : IFrameSystem
    {
        private static readonly QueryDescription Positions = QueryDescription.Create()
            .WithAll<Position>()
            .WithAll<Velocity>()
            .Build();

        public void Frame(in FrameSystemContext ctx)
        {
            var t = ctx.Time.SimulationTime.Elapsed;

            foreach (var c in ctx.World.Query(Positions))
            {
                var e = c.Entities;
                var p = c.Read<Position>();
                var v = c.Read<Velocity>();
                
                for (int i = 0; i < c.Count; i++)
                    Console.WriteLine($"{e[i]} | {p[i].Value.ToString("F3")} m | {v[i].Value.ToString("F3")} m/s | {t:F2} s ({ctx.Time.SimulationTime.Tick} tick)");
            }
        }
    }

    internal static class Program
    {
        private static int Main(string[] args)
        {
            const int TickRate = 20;

            World world = new();

            var builder = SimulationHost.CreateBuilder()
                .WithWorld(world)
                .WithTickRate(TickRate)
                .AddPhysics(new(0, -10))
                .AddSystem(new DemoViewSystem());

            var e = world.Create(new Position(new(0, 5)), new Velocity(), new RigidbodyTag());
            world.Add(e, new CircleCollider(Circle.Unit));
            world.Create(new Position(), new BoxCollider(AABB2.FromCorners(new(-10, -1), new(10, 0))));

            using var host = builder.Build();
            host.Initialize();

            using var stop = new ManualResetEventSlim(false);
            Console.CancelKeyPress += OnCancel;

            try
            {
                while (!stop.IsSet)
                {
                    host.Update();
                    stop.Wait(32);
                }

                return 0;
            }
            finally
            {
                Console.CancelKeyPress -= OnCancel;
            }

            void OnCancel(object? _, ConsoleCancelEventArgs e)
            {
                e.Cancel = true;
                stop.Set();
            }
        }
    }
}
