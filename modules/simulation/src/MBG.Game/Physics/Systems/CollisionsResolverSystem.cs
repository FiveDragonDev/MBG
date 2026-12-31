using MBG.Core.Mathematics.FixedPoint;
using MBG.Core.Mathematics.Vectors;
using MBG.Engine.Ecs.Access;
using MBG.Engine.Ecs.Entities;
using MBG.Engine.Scheduling.Systems;
using MBG.Game.Base.Components;
using MBG.Game.Physics.Components;
using MBG.Game.Physics.Components.Colliders;

namespace MBG.Game.Physics.Systems
{
    /// <summary>Discrete, frictionless, inelastic contacts. Velocity opts into equal-mass dynamics;
    /// colliders without Velocity are static. Register after movement.</summary>
    public sealed class CollisionsResolverSystem : ITickSystem
    {
        private enum ColliderType : byte
        {
            Box,
            Circle,
        }

        private readonly struct Collider
        {
            public readonly EntityHandle Entity;
            public readonly ColliderType Type;

            public Collider(EntityHandle entity, ColliderType type)
            {
                Entity = entity;
                Type = type;
            }
        }

        public int Iterations { get; }

        private readonly List<Collider> _colliders = [];

        public CollisionsResolverSystem(int iterations = 4)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(iterations);
            Iterations = iterations;
        }

        public void Tick(in TickSystemContext ctx)
        {
            _colliders.Clear();
            foreach (var chunk in ctx.World.Query<Position, BoxCollider>())
                foreach (var entity in chunk.Entities) _colliders.Add(new(entity, ColliderType.Box));
            foreach (var chunk in ctx.World.Query<Position, CircleCollider>())
                foreach (var entity in chunk.Entities) _colliders.Add(new(entity, ColliderType.Circle));

            for (int pass = 0; pass < Iterations; pass++)
                for (int i = 0; i < _colliders.Count; i++)
                    for (int j = i + 1; j < _colliders.Count; j++)
                        Resolve(ctx.World, _colliders[i], _colliders[j]);
        }

        private static void Resolve(SystemWorld world, Collider a, Collider b)
        {
            if (a.Entity == b.Entity) return;
            bool moveA = world.Has<Velocity>(a.Entity), moveB = world.Has<Velocity>(b.Entity);
            if (!moveA && !moveB) return;

            var pa = world.Read<Position>(a.Entity).Value;
            var pb = world.Read<Position>(b.Entity).Value;

            Vec2Fix32 normal;
            Fixed32 depth;
            bool hit;
            if (a.Type == ColliderType.Circle)
            {
                var ca = world.Read<CircleCollider>(a.Entity).ToWorld(pa);
                hit = b.Type == ColliderType.Circle ?
                    CollisionDetection.TryGetContact(ca, world.Read<CircleCollider>(b.Entity).ToWorld(pb), out normal, out depth) :
                    CollisionDetection.TryGetContact(ca, world.Read<BoxCollider>(b.Entity).ToWorld(pb), out normal, out depth);
            }
            else
            {
                var ba = world.Read<BoxCollider>(a.Entity).ToWorld(pa);
                hit = b.Type == ColliderType.Circle ?
                    CollisionDetection.TryGetContact(ba, world.Read<CircleCollider>(b.Entity).ToWorld(pb), out normal, out depth) :
                    CollisionDetection.TryGetContact(ba, world.Read<BoxCollider>(b.Entity).ToWorld(pb), out normal, out depth);
            }
            if (!hit) return;

            var share = moveA && moveB ? Fixed32.Half : Fixed32.One;
            var correction = normal * (depth * share);
            if (moveA) world.Write<Position>(a.Entity).Value += correction;
            if (moveB) world.Write<Position>(b.Entity).Value -= correction;

            var va = moveA ? world.Read<Velocity>(a.Entity).Value : Vec2Fix32.Zero;
            var vb = moveB ? world.Read<Velocity>(b.Entity).Value : Vec2Fix32.Zero;
            var speed = Vec2Fix32.Dot(va - vb, normal);
            if (speed >= Fixed32.Zero) return;

            var impulse = normal * (speed * share / Vec2Fix32.Dot(normal, normal));
            if (moveA) world.Write<Velocity>(a.Entity).Value -= impulse;
            if (moveB) world.Write<Velocity>(b.Entity).Value += impulse;
        }
    }
}
