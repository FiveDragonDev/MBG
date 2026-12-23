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
    .AddPhysics()
    .Build();

host.Initialize();
// Call host.Update() from the application loop.
```

`AddPhysics()` registers gravity, then movement. Call it once per builder.
The default acceleration is `(0, -9.81)`. Pass a `Vec2Fix32` to choose another
direction or magnitude; `AddPhysics(Vec2Fix32.Zero)` disables gravity.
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

Register input or other velocity-changing systems before `AddPhysics`. For finer
ordering, register `GravitySystem` and `MovementSystem` individually instead.
Both operate on existing component values, so movement sees gravity's changes
in the same tick. Structural commands are applied after all tick systems.
Frames without ticks do not modify motion.

## Numeric and model limits

The tick duration is converted from `Fixed64` to `Fixed32` once per system tick.
Quantization accumulates over time, and extremely high tick rates may produce a
zero `Fixed32` duration. Position and velocity use the range and rounding rules
of 16.16 fixed-point arithmetic; batch operations use unchecked overflow.

The batch systems reinterpret component columns as vectors. `Position` and
`Velocity` deliberately contain exactly one vector with sequential layout;
put additional body data in separate components.

There is currently no collision detection, contact resolution, mass, rotation,
drag or render interpolation. The console demo therefore models free fall.
