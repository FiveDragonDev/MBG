using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using MBG.Engine.Ecs;
using MBG.Engine.Runtime;
using MBG.Engine.Timing.Sources;
using MBG.Game.Base.Components;
using MBG.Game.Physics;
using MBG.Game.Physics.Components;
using Xunit;

namespace MBG.Game.Tests
{
    public sealed class PhysicsTests
    {
        [Fact]
        public void GravityUpdatesVelocityBeforeMovement()
        {
            World world = new();
            var entity = world.Create(new Position(new(10, 20)), new Velocity(new(4, 0)), new RigidbodyTag());
            ManualTimeSource source = new();

            using var host = SimulationHost.CreateBuilder()
                .WithWorld(world).WithTimeSource(source).WithTickRate(2)
                .AddPhysics(new(0, -8)).Build();

            host.Initialize();

            source.Advance(TimeSpan.FromSeconds(0.5));
            host.Update();
            Assert.Equal(new Vec2Fix32(4, -4), world.Read<Velocity>(entity).Value);
            Assert.Equal(new Vec2Fix32(12, 18), world.Read<Position>(entity).Value);

            source.Advance(TimeSpan.FromSeconds(0.5));
            host.Update();
            Assert.Equal(new Vec2Fix32(4, -8), world.Read<Velocity>(entity).Value);
            Assert.Equal(new Vec2Fix32(14, 14), world.Read<Position>(entity).Value);
        }

        [Fact]
        public void QueriesSelectOnlyRequiredComponents()
        {
            World world = new();
            var moving = world.Create(new Position(new(1, 2)), new Velocity(new(4, -2)));
            var stationary = world.Create(new Position(new(5, 6)), new RigidbodyTag());
            var velocityOnly = world.Create(new Velocity(new(3, 4)));
            var fallingWithoutPosition = world.Create(new Velocity(), new RigidbodyTag());
            ManualTimeSource source = new();

            using var host = SimulationHost.CreateBuilder()
                .WithWorld(world).WithTimeSource(source).WithTickRate(2)
                .AddPhysics(new(0, -8)).Build();
            host.Initialize();

            source.Advance(TimeSpan.FromSeconds(0.5));
            host.Update();

            Assert.Equal(new Vec2Fix32(3, 1), world.Read<Position>(moving).Value);
            Assert.Equal(new Vec2Fix32(4, -2), world.Read<Velocity>(moving).Value);
            Assert.Equal(new Vec2Fix32(5, 6), world.Read<Position>(stationary).Value);
            Assert.Equal(new Vec2Fix32(3, 4), world.Read<Velocity>(velocityOnly).Value);
            Assert.Equal(new Vec2Fix32(0, -4), world.Read<Velocity>(fallingWithoutPosition).Value);
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(8, 0)]
        [InlineData(0, 8)]
        public void GravityCanBeDisabledOrRedirected(int x, int y)
        {
            World world = new();
            var entity = world.Create(new Position(), new Velocity(), new RigidbodyTag());
            ManualTimeSource source = new();

            using var host = SimulationHost.CreateBuilder()
                .WithWorld(world).WithTimeSource(source).WithTickRate(2)
                .AddPhysics(Vec2Fix32.FromInt32(x, y)).Build();
            host.Initialize();

            source.Advance(TimeSpan.FromSeconds(0.5));
            host.Update();

            Assert.Equal(Vec2Fix32.FromInt32(x / 2, y / 2), world.Read<Velocity>(entity).Value);
            Assert.Equal(Vec2Fix32.FromInt32(x / 4, y / 4), world.Read<Position>(entity).Value);
        }

        [Fact]
        public void FrameWithoutTicksDoesNotMoveEntities()
        {
            World world = new();
            var entity = world.Create(new Position(new(1, 2)), new Velocity(new(3, 4)), new RigidbodyTag());
            ManualTimeSource source = new();

            using var host = SimulationHost.CreateBuilder()
                .WithWorld(world).WithTimeSource(source).WithTickRate(2).AddPhysics(new(Fixed32.Zero, Fixed32.FromDouble(-10))).Build();
            host.Initialize();

            source.Advance(TimeSpan.FromSeconds(0.25));
            host.Update();

            Assert.Equal(new Vec2Fix32(1, 2), world.Read<Position>(entity).Value);
            Assert.Equal(new Vec2Fix32(3, 4), world.Read<Velocity>(entity).Value);
        }
    }
}
