# Game module

[Documentation index](../README.md)

`MBG.Game` supplies a minimal 2D motion model using `Vec2Fix32` components.
Positions are in meters, velocities in meters per second, and accelerations in
meters per second squared. Positive Y points up.

## Setup

```csharp
using MBG.Core.Mathematics.Vectors;
using MBG.Engine.Ecs;
using MBG.Engine.Runtime;
using MBG.Game.Base.Components;
using MBG.Game.Physics;
using MBG.Game.Physics.Components;

World world = new();
var body = world.Create(
    new Position(Vec2Fix32.FromInt32(0, 10)),
    new Velocity(Vec2Fix32.FromInt32(2, 0)),
    new RigidbodyTag());

using var host = SimulationHost.CreateBuilder()
    .WithWorld(world)
    .WithTickRate(50)
    .AddPhysics(new(0, -10))
    .Build();

host.Initialize();
// Call host.Update() from the application loop.
```

`AddPhysics(gravity)` registers gravity, movement, then collision resolution. Call it once per builder.
Pass acceleration as a `Vec2Fix32`; `AddPhysics(Vec2Fix32.Zero)` disables gravity.
Each host has its own gravity configuration.

## Components and update order

| Components | Behavior |
| --- | --- |
| `Position` + `Velocity` | Moves at its current velocity |
| `RigidbodyTag` + `Velocity` | Velocity is accelerated by gravity |
| All three | Accelerates and moves |
| `Position` without `Velocity` | Remains stationary |

The tag opts into gravity; it is not a collider or a complete rigid-body model.
`RigidbodyTag` implements `ITag`: it has no per-entity value or data column.
Mixed creation with `new RigidbodyTag()` remains supported. Use
`world.AddTag<RigidbodyTag>(entity)` and `world.RemoveTag<RigidbodyTag>(entity)`
to change presence, or the corresponding `context.Commands` methods in tick
systems. These are structural operations that can migrate entities. Test presence
with `Has<RigidbodyTag>()` and filter with `WithAll`/`Without`; reading or writing
a tag value is invalid. See [ECS tags](../engine/ecs.md#presence-only-tags).
Gravity does not require position. Removing the tag stops acceleration but keeps
the existing velocity; removing velocity stops movement.

Each fixed tick uses semi-implicit Euler:

1. `velocity += gravity * dt`
2. `position += velocity * dt` (using the updated velocity)
3. Resolve collider contacts, correcting position and inward relative velocity.

Register input or other velocity-changing systems before `AddPhysics`. For finer
ordering, register `GravitySystem`, `MovementSystem`, and `CollisionsResolverSystem` individually instead.
They operate on existing component values, so movement sees gravity's changes
in the same tick. Structural commands are applied after all tick systems.
Frames without ticks do not modify motion.

## Colliders

`BoxCollider` wraps Core's `AABB2`; `CircleCollider` wraps Core's `Circle`.
Both live in `MBG.Game.Physics.Components.Colliders`. Shapes use local coordinates:
their center is an offset from the entity's `Position`. `ToWorld(position)` returns
the translated Core shape for manual intersection queries.

```csharp
var ball = world.Create(new Position(new(0, 5)), new Velocity(), new RigidbodyTag());
world.Add(ball, new CircleCollider(Circle.FromCenterRadius(Vec2Fix32.Zero, Fixed32.Half)));
world.Create(new Position(),
    new BoxCollider(AABB2.FromCorners(new(-10, -1), new(10, 0))));
```

This example additionally imports `MBG.Core.Geometry`, `MBG.Core.Mathematics.FixedPoint`,
and `MBG.Game.Physics.Components.Colliders`.

- A collider needs `Position` to participate. Empty boxes and circles with non-positive radius are ignored.
- With `Velocity`, an entity is a dynamic body of unit mass, even without `RigidbodyTag`.
  Without `Velocity`, it is a static obstacle. The tag only enables gravity.
- All box/circle pairings are supported. Both components can coexist as two shapes
  attached to one entity; shapes on the same entity do not collide with each other.
- Contacts remove inward relative normal velocity, preserving tangential movement.
  Dynamic pairs share positional correction and impulse equally. There is no bounce or friction.
- `CollisionDetection.TryGetContact` accepts world-space Core shapes and returns a
  normal from the second shape toward the first, plus penetration depth. Touching
  counts as a contact with zero depth. Containment and coincident centers are supported.
- The resolver uses four sequential passes by default; configure this with
  `new CollisionsResolverSystem(iterations)` when registering systems individually.

## Numeric and model limits

The tick duration is converted from `Fixed64` to `Fixed32` once per system tick.
Quantization accumulates over time, and extremely high tick rates may produce a
zero `Fixed32` duration. Position and velocity use the range and rounding rules
of 16.16 fixed-point arithmetic; batch operations use unchecked overflow.

The batch systems reinterpret component columns as vectors. `Position` and
`Velocity` deliberately contain exactly one vector with sequential layout;
put additional body data in separate components.

Collision detection is discrete and checks all shape pairs, O(iterations * n²).
Fast bodies can tunnel through thin obstacles between ticks. Sequential resolution
depends on query order and does not guarantee complete separation in dense stacks.
Fixed-point rounding can leave tiny residual overlaps. Keep coordinates, radii,
penetration depths and relative velocities within the 16.16 arithmetic range.
There is no configurable mass, rotation, drag or render interpolation.
The console demo drops a circle onto a static box floor.
