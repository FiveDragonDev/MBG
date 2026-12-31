using MBG.Core.Geometry;
using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using MBG.Engine.Ecs;
using MBG.Engine.Runtime;
using MBG.Engine.Timing.Sources;
using MBG.Game.Base.Components;
using MBG.Game.Physics;
using MBG.Game.Physics.Components;
using MBG.Game.Physics.Components.Colliders;
using Xunit;

namespace MBG.Engine.Tests.Integration
{
    [Trait("Category", "Integration")]
    public class PhysicsScenarioTests
    {
        [Fact]
        public void RealPhysicsAcrossChunksMatchesDiscreteTrajectoryRegardlessOfFrameGrouping()
        {
            var singles = RunTrajectory(1);
            var grouped = RunTrajectory(4);
            Assert.Equal(singles, grouped);
        }

        private static Vec2Fix32[] RunTrajectory(int ticksPerFrame)
        {
            World world = new(chunkCapacity: 3);
            var falling = Enumerable.Range(0, 40).Select(i => world.Create(
                new Position(Vec2Fix32.FromInt32(i * 2, 100)),
                new Velocity(Vec2Fix32.FromInt32(2, 0)), new RigidbodyTag())).ToArray();
            var coasting = world.Create(new Position(Vec2Fix32.FromInt32(0, 200)), new Velocity(Vec2Fix32.FromInt32(2, 0)));
            var stationary = world.Create(new Position(Vec2Fix32.FromInt32(0, 300)), new RigidbodyTag());
            ManualTimeSource time = new();
            using var host = new SimulationHostBuilder().WithWorld(world).WithTimeSource(time).WithTickRate(4)
                .AddPhysics(Vec2Fix32.FromInt32(0, -8)).Build();
            host.Update();
            for (int ticks = ticksPerFrame; ticks <= 16; ticks += ticksPerFrame)
            {
                time.Advance(TimeSpan.FromMilliseconds(250 * ticksPerFrame));
                host.Update();
                for (int i = 0; i < falling.Length; i++)
                {
                    // dt=1/4, gravity=-8: v[n]=-2n, y[n]=100-n(n+1)/4.
                    Vec2Fix32 expected = new(Fixed32.FromDouble(i * 2 + ticks / 2d), Fixed32.FromDouble(100 - ticks * (ticks + 1) / 4d));
                    Assert.Equal(expected, world.Read<Position>(falling[i]).Value);
                    Assert.Equal(Vec2Fix32.FromInt32(2, -2 * ticks), world.Read<Velocity>(falling[i]).Value);
                }
                Assert.Equal(new Vec2Fix32(Fixed32.FromDouble(ticks / 2d), (Fixed32)200), world.Read<Position>(coasting).Value);
                Assert.Equal(Vec2Fix32.FromInt32(0, 300), world.Read<Position>(stationary).Value);
                host.Update();
                Assert.Equal((ulong)ticks, host.Clock.Current.Tick);
            }
            return falling.Select(entity => world.Read<Position>(entity).Value).ToArray();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void FallingBodyLandsAndRemainsOnStaticFloor(bool circle)
        {
            World world = new(chunkCapacity: 2);
            var floor = world.Create(new Position(Vec2Fix32.FromInt32(0, -1)),
                new BoxCollider(AABB2.FromCenterSize(Vec2Fix32.Zero, Vec2Fix32.FromInt32(20, 2))));
            var body = world.Create(new Position(Vec2Fix32.FromInt32(0, 4)), new Velocity(), new RigidbodyTag());
            if (circle) world.Add(body, new CircleCollider(Circle.FromCenterRadius(Vec2Fix32.Zero, Fixed32.One)));
            else world.Add(body, new BoxCollider(AABB2.FromCenterSize(Vec2Fix32.Zero, Vec2Fix32.FromInt32(2, 2))));
            ManualTimeSource time = new();
            using var host = new SimulationHostBuilder().WithWorld(world).WithTimeSource(time).WithTickRate(8)
                .AddPhysics(Vec2Fix32.FromInt32(0, -8)).Build();
            for (int tick = 1; tick <= 40; tick++)
            {
                time.Advance(TimeSpan.FromMilliseconds(125));
                host.Update();
                var position = world.Read<Position>(body).Value;
                Assert.True(position.Y >= Fixed32.One, $"Body penetrated floor on tick {tick}");
                Assert.Equal(Fixed32.Zero, position.X);
                Assert.Equal(Vec2Fix32.FromInt32(0, -1), world.Read<Position>(floor).Value);
                if (tick >= 8)
                {
                    Assert.Equal(Fixed32.One, position.Y);
                    Assert.Equal(Vec2Fix32.Zero, world.Read<Velocity>(body).Value);
                }
            }
        }
    }
}
