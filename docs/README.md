# Technical Reference

[Repository index](../README.md)

## Structure and dependencies

For a first session, start with the [runnable ECS example](engine/ecs-systems.md#complete-example),
then read [system lifecycle](engine/systems.md) and [World access](engine/ecs.md).
For callback contexts and access lifetimes, see the [ECS system API](engine/ecs-systems.md).

- [Modules, projects and dependencies](architecture/README.md) — repository layout, module boundaries, assembly references, external packages and engine call chain.
- [Rendering and backend contracts](architecture/graphics.md) — resources, vertex formats, command submission and OpenGL execution.
- [Graphics integration results](architecture/graphics-integration.md) — verified scenarios, measurements and remaining limits.
- [Windows and events](platform/README.md) — GLFW setup, event payloads, framebuffer sizing and lifetime.

## Numeric types

| Page | Scope |
| --- | --- |
| [Core overview](core/README.md) | Type selection, units, representation rules |
| [Fixed32 / Fixed64 / FixedMath](core/mathematics/fixed-point.md) | Q formats, intermediate products, overflow, rounding, square roots |
| [Angle32](core/mathematics/angles.md) | Cyclic representation, shortest arc, trigonometry |
| [Norm16](core/mathematics/normalized.md) | Fraction quantization, saturation, conversions |
| [Vec2Fix32](core/mathematics/vectors.md) | Lengths, distances, normalization, wide intermediates |

## Geometry and execution

- [Geometry queries](core/geometry/README.md) — primitive factories, intersections, tolerances, algorithms, edge cases.
- [Motion and collisions](game/README.md) — movement, gravity, contact resolution, units and system registration.
- [Clock and simulation loop](engine/README.md) — clock state, snapshots, update order, tick limit, timing error.
- [Systems and scheduler](engine/systems.md) — call contracts, implementation example, state interpolation.
- [ECS system integration](engine/ecs-systems.md) — command writers, deferred results, playback barriers, complete example.
- [ECS world](engine/ecs.md) — components, archetypes, queries, access views and structural commands.
- [Entity lifetimes](engine/entities.md) — handles, generations, reuse and iteration.
- [Engine source layout](engine/structure.md) — implementation responsibilities and dependency boundaries.

Build, test and demo commands are in the [repository README](../README.md#build-and-run).
