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

namespace MBG.Game.Tests
{
    public sealed class CollisionTests
    {
        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void DynamicBodyStopsAgainstStaticCollider(bool movingCircle, bool staticCircle)
        {
            World world = new();
            var body = world.Create(new Position(new(-3, 0)), new Velocity(new(4, 0)));
            var wall = world.Create(new Position());
            if (movingCircle) world.Add(body, new CircleCollider(Circle.FromCenterRadius(Vec2Fix32.Zero, Fixed32.One)));
            else world.Add(body, new BoxCollider(AABB2.FromCenterSize(Vec2Fix32.Zero, new(2, 2))));
            if (staticCircle) world.Add(wall, new CircleCollider(Circle.FromCenterRadius(Vec2Fix32.Zero, Fixed32.One)));
            else world.Add(wall, new BoxCollider(AABB2.FromCenterSize(Vec2Fix32.Zero, new(2, 2))));

            Step(world);

            Assert.Equal(new Vec2Fix32(-2, 0), world.Read<Position>(body).Value);
            Assert.Equal(Vec2Fix32.Zero, world.Read<Velocity>(body).Value);
            Assert.Equal(Vec2Fix32.Zero, world.Read<Position>(wall).Value);
        }

        [Fact]
        public void EqualMassBodiesShareCorrectionAndNormalVelocity()
        {
            World world = new();
            var a = world.Create(new Position(new(-2, 0)), new Velocity(new(2, 0)), new BoxCollider(AABB2.Unit));
            var b = world.Create(new Position(), new Velocity(new(-1, 0)), new BoxCollider(AABB2.Unit));
            Step(world);
            Assert.Equal(new Vec2Fix32(Fixed32.FromDouble(-1.25), Fixed32.Zero), world.Read<Position>(a).Value);
            Assert.Equal(new Vec2Fix32(Fixed32.FromDouble(-0.25), Fixed32.Zero), world.Read<Position>(b).Value);
            Assert.Equal(new Vec2Fix32(Fixed32.Half, Fixed32.Zero), world.Read<Velocity>(a).Value);
            Assert.Equal(world.Read<Velocity>(a).Value, world.Read<Velocity>(b).Value);
        }

        [Fact]
        public void LocalOffsetAndTangentialVelocityArePreserved()
        {
            World world = new();
            var body = world.Create(new Position(new(0, 2)), new Velocity(new(2, -2)),
                new CircleCollider(Circle.FromCenterRadius(new(0, 1), Fixed32.One)));
            world.Create(new Position(), new BoxCollider(AABB2.FromCorners(new(-10, -1), new(10, 1))));
            Step(world);
            Assert.Equal(new Vec2Fix32(1, 1), world.Read<Position>(body).Value);
            Assert.Equal(new Vec2Fix32(2, 0), world.Read<Velocity>(body).Value);
        }

        [Fact]
        public void ContainedShapesUseDistanceToExitRatherThanOverlapWidth()
        {
            var outer = AABB2.FromCorners(new(-5, -5), new(5, 5));
            Assert.True(CollisionDetection.TryGetContact(AABB2.Unit, outer, out var normal, out var depth));
            Assert.Equal(-Vec2Fix32.UnitX, normal);
            Assert.Equal(Fixed32.FromDouble(5.5), depth);
            Assert.True(CollisionDetection.TryGetContact(Circle.Unit, outer, out normal, out depth));
            Assert.Equal(-Vec2Fix32.UnitX, normal);
            Assert.Equal(Fixed32.FromDouble(5.5), depth);
        }

        [Fact]
        public void CircleCornerContactUsesRadialNormalAndRejectsBoundingBoxFalsePositive()
        {
            var box = AABB2.FromCorners(new(-1, -1), new(1, 1));
            var circle = Circle.FromCenterRadius(new(4, 5), Fixed32.FromInt32(6));
            Assert.True(CollisionDetection.TryGetContact(circle, box, out var normal, out var depth));
            Assert.Equal(Fixed32.One, depth);
            Assert.InRange(normal.X.Raw, Fixed32.FromDouble(0.6).Raw - 1, Fixed32.FromDouble(0.6).Raw + 1);
            Assert.InRange(normal.Y.Raw, Fixed32.FromDouble(0.8).Raw - 1, Fixed32.FromDouble(0.8).Raw + 1);
            Assert.True(CollisionDetection.TryGetContact(box, circle, out var reverse, out var reverseDepth));
            Assert.Equal(-normal, reverse);
            Assert.Equal(depth, reverseDepth);
            Assert.False(CollisionDetection.TryGetContact(Circle.FromCenterRadius(new(2, 2), Fixed32.One), box, out _, out _));
        }

        [Fact]
        public void CoincidentCirclesHaveDeterministicContactAndInvalidShapesAreIgnored()
        {
            Assert.True(CollisionDetection.TryGetContact(Circle.Unit, Circle.Unit, out var normal, out var depth));
            Assert.Equal(Vec2Fix32.UnitX, normal);
            Assert.Equal(Fixed32.One, depth);
            Assert.False(CollisionDetection.TryGetContact(default(Circle), Circle.Unit, out _, out _));
            Assert.False(CollisionDetection.TryGetContact(AABB2.Empty, Circle.Unit, out _, out _));
        }

        [Fact]
        public void RestingCircleStaysOnFloorUnderGravity()
        {
            World world = new();
            var body = world.Create(new Position(new(0, 1)), new Velocity(), new RigidbodyTag());
            world.Add(body, new CircleCollider(Circle.FromCenterRadius(Vec2Fix32.Zero, Fixed32.One)));
            world.Create(new Position(), new BoxCollider(AABB2.FromCorners(new(-10, -1), new(10, 0))));
            ManualTimeSource source = new();
            using var host = SimulationHost.CreateBuilder().WithWorld(world).WithTimeSource(source)
                .WithTickRate(50).AddPhysics(new(0, -10)).Build();
            host.Initialize();
            for (int i = 0; i < 100; i++)
            {
                source.Advance(TimeSpan.FromMilliseconds(20));
                host.Update();
            }
            Assert.Equal(new Vec2Fix32(0, 1), world.Read<Position>(body).Value);
            Assert.Equal(Vec2Fix32.Zero, world.Read<Velocity>(body).Value);
        }

        private static void Step(World world)
        {
            ManualTimeSource source = new();
            using var host = SimulationHost.CreateBuilder().WithWorld(world).WithTimeSource(source)
                .WithTickRate(2).AddPhysics(Vec2Fix32.Zero).Build();
            host.Initialize();
            source.Advance(TimeSpan.FromSeconds(0.5));
            host.Update();
        }
    }
}
