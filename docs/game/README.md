# Motion and collisions

[Documentation](../README.md) | [Simulation](../engine/README.md) | [Geometry](../core/geometry/README.md)

`MBG.Game` supplies a minimal 2D motion model using `Vec2Fix32` components.
Positions are in meters, velocities in meters per second, and accelerations in
meters per second squared. Positive Y points up.

## API map

| Type / extension | Namespace | Purpose |
| --- | --- | --- |
| `Position` | `MBG.Game.Base.Components` | Mutable `Value: Vec2Fix32` position |
| `Velocity` | `MBG.Game.Physics.Components` | Mutable `Value: Vec2Fix32` velocity |
| `RigidbodyTag` | `MBG.Game.Physics.Components` | Presence-only gravity opt-in |
| `BoxCollider`, `CircleCollider` | `MBG.Game.Physics.Components.Colliders` | Local shape and `ToWorld(position)` conversion |
| `AddPhysics(gravity)` | `MBG.Game.Physics` | Register gravity, movement and collision systems |
| `MovementSystem` | `MBG.Game.Base.Systems` | Integrate positions from velocities |
| `GravitySystem`, `CollisionsResolverSystem` | `MBG.Game.Physics.Systems` | Apply acceleration and solve contacts |
| `CollisionDetection` | `MBG.Game.Physics` | World-space box/circle `TryGetContact` overloads |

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
The rendering demo does not instantiate these systems; add a host to an application
loop or use a manual time source as shown below.

## Controlled stepping

This complete example advances ten seconds of source time without a window or
real-time waits. It creates a dynamic circle and a static box floor:

```csharp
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

World world = new();
var ball = world.Create(new Position(new(0, 5)), new Velocity(), new RigidbodyTag());
world.Add(ball, new CircleCollider(Circle.FromCenterRadius(Vec2Fix32.Zero, Fixed32.Half)));
world.Create(new Position(),
    new BoxCollider(AABB2.FromCorners(new(-10, -1), new(10, 0))));

ManualTimeSource source = new();
using var host = SimulationHost.CreateBuilder()
    .WithWorld(world)
    .WithTimeSource(source)
    .WithTickRate(50)
    .AddPhysics(new(0, -10))
    .Build();

for (int i = 0; i < 500; i++)
{
    source.Advance(TimeSpan.FromMilliseconds(20));
    host.Update();
}

Console.WriteLine(world.Read<Position>(ball).Value);
Console.WriteLine(world.Read<Velocity>(ball).Value);
```

Advance one interval per update when every tick must execute. Advancing ten seconds
in one update would apply the host's default five-tick budget and discard excess
whole ticks; see [workload limits](../engine/timing.md#workload-limits).

## Contact resolution internals

At each tick the resolver rebuilds a reusable list of entity/shape pairs, visiting
box queries before circle queries. Each pass visits all unordered pairs, skips
shapes attached to the same entity and static/static pairs, and reads current
positions before testing contact. Corrections are visible to later pairs in that
same pass. There is no spatial index or persistent contact cache.

Box contacts choose the smallest separating axis displacement. For a circle whose
center is inside a box, the selected displacement includes the circle radius.
Otherwise, circle/box contact uses the closest box point. Circle/circle contacts
use center distance; coincident centers use the positive X axis. Equal-depth axis
candidates keep the first candidate in the order -X, +X, -Y, +Y.

For dynamic bodies, the resolver applies `normal * depth * share`, where `share`
is one half for two dynamic bodies and one for a dynamic/static pair. It removes
negative relative normal speed, dividing by `Dot(normal, normal)` to account for
the quantized normal length. The solver has no contact event API.

Source: [motion components and system](../../modules/simulation/src/MBG.Game/Base),
[physics implementation](../../modules/simulation/src/MBG.Game/Physics).
