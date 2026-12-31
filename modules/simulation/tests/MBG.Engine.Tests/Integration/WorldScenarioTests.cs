using MBG.Engine.Ecs;
using MBG.Engine.Ecs.Commands;
using MBG.Engine.Ecs.Components;
using MBG.Engine.Ecs.Entities;
using MBG.Engine.Ecs.Queries;
using Xunit;

namespace MBG.Engine.Tests.Integration
{
    [Trait("Category", "Integration")]
    public class WorldScenarioTests
    {
        private struct Position { public long X, Y, Z; }
        private struct Velocity { public int X; }
        private readonly struct Frozen : ITag;
        private readonly record struct State(long X, int? Velocity, bool Frozen);

        [Theory]
        [InlineData(1, 734)]
        [InlineData(3, 5729)]
        [InlineData(17, 42)]
        public void DeferredWorldLifecycleMatchesIndependentModel(int capacity, int seed)
        {
            World world = new(0, capacity);
            CommandBuffer commands = new(world);
            Dictionary<EntityHandle, State> model = [];
            List<EntityHandle> retired = [];
            Random random = new(seed);
            var all = QueryDescription.Create().Build();
            var moving = QueryDescription.Create().WithAll<Position>().WithAll<Velocity>().Without<Frozen>().Build();
            // Retain the enumerable before any component or archetype exists.
            var movingRows = world.ReadOnly.Query(moving);

            for (int step = 0; step < 600; step++)
            {
                if (step % 150 == 149)
                {
                    retired.AddRange(model.Keys);
                    world.Clear();
                    model.Clear();
                }

                // Grow beyond multiple chunks, then mix structural edits with slot reuse.
                if (model.Count < 40 || random.Next(4) == 0)
                {
                    Position payload = new() { X = step, Y = -step, Z = step * 3L };
                    var ticket = commands.Writer.Create(payload, new Velocity { X = step % 7 });
                    payload.X = -999;
                    Assert.False(commands.TryResolve(ticket, out _));
                    int count = world.EntityCount;
                    Assert.Equal(model.Count, count);
                    commands.Playback();
                    var created = commands.Resolve(ticket);
                    model.Add(created, new(step, step % 7, false));
                }
                else
                {
                    var entity = model.Keys.ElementAt(random.Next(model.Count));
                    var state = model[entity];
                    switch (random.Next(5))
                    {
                        case 0:
                            commands.Destroy(entity);
                            retired.Add(entity);
                            model.Remove(entity);
                            break;
                        case 1:
                            if (state.Velocity.HasValue) commands.Remove<Velocity>(entity);
                            else commands.Add(entity, new Velocity { X = step % 7 });
                            model[entity] = state with { Velocity = state.Velocity.HasValue ? null : step % 7 };
                            break;
                        case 2:
                            if (state.Frozen) commands.Writer.RemoveTag<Frozen>(entity);
                            else commands.Writer.AddTag<Frozen>(entity);
                            model[entity] = state with { Frozen = !state.Frozen };
                            break;
                        case 3:
                            commands.Set(entity, new Position { X = step, Y = -step, Z = step * 3L });
                            model[entity] = state with { X = step };
                            break;
                        case 4:
                            commands.Remove<Position>(entity);
                            commands.Add(entity, new Position { X = step, Y = -step, Z = step * 3L });
                            model[entity] = state with { X = step };
                            break;
                    }
                    commands.Playback();
                }

                // Record while traversing; changes become visible only after the lease ends.
                foreach (var chunk in world.Access.Query(moving))
                {
                    var positions = chunk.Read<Position>();
                    var velocities = chunk.Read<Velocity>();
                    for (int row = 0; row < chunk.Count; row++)
                    {
                        var entity = chunk.Entities[row];
                        long next = model[entity].X + model[entity].Velocity!.Value;
                        commands.Set(entity, new Position { X = positions[row].X + velocities[row].X, Y = -next, Z = next * 3 });
                        model[entity] = model[entity] with { X = next };
                    }
                    Assert.Throws<InvalidOperationException>(() => commands.Playback());
                }
                commands.Playback();

                HashSet<EntityHandle> seen = [];
                foreach (var chunk in world.ReadOnly.Query(all))
                {
                    foreach (var entity in chunk.Entities)
                    {
                        Assert.True(seen.Add(entity), $"Duplicate entity at seed={seed}, step={step}");
                        Assert.True(model.TryGetValue(entity, out var expected));
                        Assert.True(world.IsAlive(entity));
                        var position = world.Read<Position>(entity);
                        Assert.Equal(expected.X, position.X);
                        Assert.Equal(-expected.X, position.Y);
                        Assert.Equal(expected.X * 3, position.Z);
                        Assert.Equal(expected.Velocity.HasValue, world.Has<Velocity>(entity));
                        if (expected.Velocity is int velocity) Assert.Equal(velocity, world.Read<Velocity>(entity).X);
                        Assert.Equal(expected.Frozen, world.Has<Frozen>(entity));
                    }
                }
                Assert.True(seen.SetEquals(model.Keys), $"Entity set mismatch at seed={seed}, step={step}");
                Assert.Equal(model.Count, world.EntityCount);

                HashSet<EntityHandle> matches = [];
                foreach (var chunk in movingRows)
                    foreach (var entity in chunk.Entities) Assert.True(matches.Add(entity));
                Assert.True(matches.SetEquals(model.Where(pair => pair.Value.Velocity.HasValue && !pair.Value.Frozen).Select(pair => pair.Key)));
                foreach (var dead in retired)
                {
                    Assert.False(world.IsAlive(dead));
                    Assert.False(world.Destroy(dead));
                }
            }
        }

        [Fact]
        public void FailedBatchPreservesPrefixExpiresTicketsAndCanResume()
        {
            World world = new(chunkCapacity: 1);
            CommandBuffer commands = new(world);
            CommandBuffer other = new(world);
            var ticket = commands.Create(new Position { X = 7 });
            commands.Set(ticket, new Position { X = 8 });
            commands.Remove<Position>(ticket);
            commands.Set(ticket, new Position { X = 9 });
            var skipped = commands.Create(new Velocity { X = 10 });
            Assert.Throws<ArgumentException>(() => other.Writer.Destroy(ticket));
            var error = Assert.Throws<InvalidOperationException>(() => commands.Playback());
            Assert.Contains("operation=Set", error.Message);
            var survivor = commands.Resolve(ticket);
            Assert.True(world.IsAlive(survivor));
            Assert.False(world.Has<Position>(survivor));
            Assert.False(commands.TryResolve(skipped, out _));
            Assert.Equal(1, world.EntityCount);
            commands.Playback();
            Assert.Equal(1, world.EntityCount);

            commands.Destroy(survivor);
            var replacement = commands.Create(new Position { X = 42 }, new Frozen());
            commands.Destroy(survivor);
            Assert.False(commands.TryResolve(ticket, out _));
            commands.Playback();
            var live = commands.Resolve(replacement);
            Assert.False(world.IsAlive(survivor));
            Assert.True(world.IsAlive(live));
            Assert.Equal(42, world.Read<Position>(live).X);
            Assert.True(world.Has<Frozen>(live));
            Assert.Equal(1, world.EntityCount);

            var cancelled = commands.Create(new Position());
            commands.Clear();
            commands.Playback();
            Assert.False(commands.TryResolve(cancelled, out _));
            Assert.Equal(1, world.EntityCount);
        }

        [Fact]
        public void QueryFailureReleasesWorldAndCopiedCreationOwnsItsPayload()
        {
            World world = new(chunkCapacity: 1);
            var source = world.Create(new Position { X = 17, Y = 19, Z = 23 });
            var copy = world.Create(in world.Read<Position>(source));
            CommandBuffer commands = new(world);
            var ticket = commands.Writer.Create(in world.Read<Position>(source), new Velocity { X = 5 });
            Assert.Throws<ArithmeticException>(() =>
            {
                foreach (var chunk in world.Access.Query<Position>())
                {
                    Assert.Throws<InvalidOperationException>(() => world.Destroy(source));
                    world.Access.Set(source, new Position { X = 99 });
                    throw new ArithmeticException();
                }
            });
            Assert.True(world.Destroy(source));
            commands.Playback();
            foreach (var entity in new[] { copy, commands.Resolve(ticket) })
            {
                Assert.Equal(17, world.Read<Position>(entity).X);
                Assert.Equal(19, world.Read<Position>(entity).Y);
                Assert.Equal(23, world.Read<Position>(entity).Z);
            }
            Assert.Equal(5, world.Read<Velocity>(commands.Resolve(ticket)).X);
        }
    }
}
