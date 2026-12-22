using MBG.Core.Mathematics.FixedPoint;
using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Access;
using MBG.Engine.Ecs.Commands;
using MBG.Engine.Ecs.Commands.Deferred;
using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Queries;
using MBG.Engine.Runtime;
using MBG.Engine.Scheduling;
using MBG.Engine.Scheduling.Systems;
using MBG.Engine.Timing.Sources;
using MBG.Engine.Timing.Ticks;
using Xunit;

namespace MBG.Engine.Tests.Runtime
{
    public class SimulationHostTests
    {
        public struct Position
        {
            public Fixed64 X;
        }
        public struct Velocity
        {
            public Fixed64 X;
        }
        private struct Marker;

        private sealed class MovementSystem(Query query) : ITickSystem
        {
            public int Ticks;

            public void Tick(ReadOnlyWorld world, WorldAccess access, in TickContext ctx, CommandWriter commands, DeferredEntityResolver resolver)
            {
                Ticks++;
            
                foreach (var chunk in access.Query(query))
                {
                    var positions = chunk.Get<Position>();
                    var velocities = chunk.Read<Velocity>();
                    for (int i = 0; i < chunk.Count; i++) positions[i].X += velocities[i].X * ctx.DeltaTime;
                }
            }
        }

        private sealed class PositionFrameSystem(EntityHandle entity) : IFrameSystem
        {
            public int Frames;
            public Fixed64 LastPosition;
            public ulong LastTick;

            public void Frame(ReadOnlyWorld world, in ClockSnapshot clock)
            {
                Frames++;

                LastPosition = world.Get<Position>(entity).X;
                LastTick = clock.Current.Tick;
            }
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(20, 1)]
        [InlineData(60, 3)]
        [InlineData(200, 5)]
        public void MovementAndFrameObserveFixedTicks(int milliseconds, int expectedTicks)
        {
            World world = new();
            var entity = world.CreateEntity();
            world.Add(entity, new Position());
            world.Add(entity, new Velocity { X = Fixed64.One });

            var query = world.CreateQueryBuilder().WithAll<Position>().WithAll<Velocity>().Build();
            MovementSystem movement = new(query);
            PositionFrameSystem frame = new(entity);
            SequentialScheduler scheduler = new();

            scheduler.AddTickSystem(movement);
            scheduler.AddFrameSystem(frame);

            ManualTimeSource source = new();
            SimulationHost host = new(world, new SimulationPolicy(), TickRate.Default, source, scheduler);

            source.Advance(TimeSpan.FromMilliseconds(milliseconds));
            host.Update();

            Assert.Same(world, host.World);
            Assert.Equal(expectedTicks, movement.Ticks);
            Assert.Equal(1, frame.Frames);
            Assert.Equal((ulong)expectedTicks, frame.LastTick);

            Assert.Equal(TickRate.Default.DeltaTime * Fixed64.FromUInt64((ulong)expectedTicks), frame.LastPosition);
            Assert.Equal(world.Get<Position>(entity).X, frame.LastPosition);

            host.Update();
            Assert.Equal(expectedTicks, movement.Ticks);
            Assert.Equal(2, frame.Frames);
        }

        private sealed class Producer(EntityHandle entity, World owner) : ITickSystem
        {
            public void Tick(ReadOnlyWorld world, WorldAccess access, in TickContext ctx, CommandWriter commands, DeferredEntityResolver resolver)
            {
                access.Get<Position>(entity).X += Fixed64.One;
                if (!world.Has<Marker>(entity)) commands.Add(entity, new Marker());

                Assert.Null(typeof(CommandWriter).GetMethod("Playback"));
                Assert.Throws<InvalidOperationException>(() => owner.CreateEntity());
            }
        }

        private sealed class Observer(EntityHandle entity) : ITickSystem, IFrameSystem
        {
            public readonly List<bool> TickMarkers = [];
            public readonly List<Fixed64> Positions = [];
            
            public bool FrameMarker;

            public void Tick(ReadOnlyWorld world, WorldAccess access, in TickContext ctx, CommandWriter commands, DeferredEntityResolver resolver)
            {
                TickMarkers.Add(world.Has<Marker>(entity));
                Positions.Add(world.Get<Position>(entity).X);
            }

            public void Frame(ReadOnlyWorld world, in ClockSnapshot clock) => FrameMarker = world.Has<Marker>(entity);
        }

        [Fact]
        public void PlaybackRunsAfterAllSystemsButBeforeNextTickAndFrame()
        {
            World world = new();
            var entity = world.CreateEntity();
            world.Add(entity, new Position());

            SequentialScheduler scheduler = new();
            Observer observer = new(entity);

            scheduler.AddTickSystem(new Producer(entity, world));
            scheduler.AddTickSystem(observer);
            scheduler.AddFrameSystem(observer);
            
            ManualTimeSource source = new();
            SimulationHost host = new(world, new SimulationPolicy(), TickRate.Default, source, scheduler);
            
            source.Advance(TimeSpan.FromMilliseconds(40));
            
            host.Update();
            Assert.Equal(new[] { false, true }, observer.TickMarkers);
            Assert.Equal(new[] { Fixed64.One, Fixed64.FromUInt64(2) }, observer.Positions);

            Assert.True(observer.FrameMarker);
        }
/*
        [Fact]
        public void PauseRunsOnlyFrameAndFrameContractContainsNoWritableAccess()
        {
            var method = typeof(IFrameSystem).GetMethod("Frame")!;
            Assert.Equal(2, method.GetParameters().Length);
            
            Assert.Equal(typeof(ReadOnlyWorld), method.GetParameters()[0].ParameterType);
            Assert.Equal(typeof(ClockSnapshot).MakeByRefType(), method.GetParameters()[1].ParameterType);

            World world = new();
            var entity = world.CreateEntity();
            world.Add(entity, new Position());
            
            PositionFrameSystem frame = new(entity);
            SequentialScheduler scheduler = new();
            scheduler.AddFrameSystem(frame);
            
            ManualTimeSource source = new();
            SimulationHost host = new(world, new SimulationPolice { IsSimulationPaused = true }, TickRate.Default, source, scheduler);
            
            source.Advance(TimeSpan.FromSeconds(1));
            host.Update();
            Assert.Equal(1, frame.Frames);
            Assert.Equal(0UL, host.Clock.Current.Tick);
        }*/

        private sealed class FailingSystem : ITickSystem
        {
            public bool Fail = true;
            
            public void Tick(ReadOnlyWorld world, WorldAccess access, in TickContext ctx, CommandWriter commands, DeferredEntityResolver resolver)
            {
                if (!Fail) return;
                
                commands.CreateEntity();
                throw new ArithmeticException();
            }
        }

        [Fact]
        public void FailedTickDiscardsCommandsAndReleasesHostPhase()
        {
            World world = new();
            SequentialScheduler scheduler = new();
            FailingSystem system = new();
            scheduler.AddTickSystem(system);

            ManualTimeSource source = new();
            SimulationHost host = new(world, new SimulationPolicy(), TickRate.Default, source, scheduler);
            source.Advance(TimeSpan.FromMilliseconds(20));
            
            Assert.Throws<ArithmeticException>(() => host.Update());
            Assert.Equal(0, world.EntityCount);
            
            var entity = world.CreateEntity();
            system.Fail = false;
            
            source.Advance(TimeSpan.FromMilliseconds(20));
            host.Update();
            Assert.Equal(1, world.EntityCount);
            Assert.True(world.IsAlive(entity));
        }
    }
}
