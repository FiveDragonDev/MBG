# Technical documentation

[Repository](../README.md)

These pages describe the implemented APIs, their lifetime and numeric contracts,
and the mechanisms behind the main components. Complete examples include imports;
short recipes identify the objects they assume already exist.

## Start with a task

| Goal | Start here | Continue with |
| --- | --- | --- |
| Build, run or verify the source | [Getting started](getting-started.md) | [Dependencies](architecture/README.md) |
| Perform numeric calculations | [Type selection](core/README.md) | [Fixed-point](core/mathematics/fixed-point.md), [vectors](core/mathematics/vectors.md) |
| Process arrays or component columns | [Batch operations](core/mathematics/batch.md) | [Queries](engine/queries.md) |
| Test shapes or cast a ray | [Geometry](core/geometry/README.md) | [Contact resolution](game/README.md) |
| Store and query state | [ECS world](engine/ecs.md) | [Queries](engine/queries.md), [deferred commands](engine/commands.md) |
| Schedule fixed updates | [Simulation](engine/README.md) | [Complete system example](engine/ecs-systems.md), [timing](engine/timing.md) |
| Add movement and collisions | [Motion and collisions](game/README.md) | [System ordering](engine/systems.md) |
| Open a window | [Windowing](platform/README.md) | [Rendering setup](graphics/README.md) |
| Draw or upload resources | [Rendering](graphics/README.md) | [Resources and pipelines](graphics/resources.md), [passes and commands](graphics/commands.md) |

## API reference by area

### Mathematics and geometry

- [Overview and units](core/README.md)
- [Fixed32, Fixed64 and FixedMath](core/mathematics/fixed-point.md)
- [Angle32](core/mathematics/angles.md)
- [Norm16](core/mathematics/normalized.md)
- [Vec2Fix32](core/mathematics/vectors.md)
- [Span-based batch operations](core/mathematics/batch.md)
- [AABB2, Circle, Ray2 and Seg2](core/geometry/README.md)

### State and execution

- [Simulation setup and update sequence](engine/README.md)
- [World, components and tags](engine/ecs.md)
- [Query filters, chunks and access lifetimes](engine/queries.md)
- [Deferred commands and creation tickets](engine/commands.md)
- [Systems, ownership and interpolation](engine/systems.md)
- [System callback examples](engine/ecs-systems.md)
- [Time sources, tick budgets and clock precision](engine/timing.md)
- [Entity handles and lifetime storage](engine/entities.md)
- [Motion, gravity and collisions](game/README.md)

### Windowing and rendering

- [Windows, event pumping and framebuffer size](platform/README.md)
- [Device setup and first frame](graphics/README.md)
- [Buffers, textures, samplers and pipelines](graphics/resources.md)
- [Passes, recording, uploads and presentation](graphics/commands.md)
- [Resource ownership, cancellation and shutdown](graphics/lifetimes.md)
- [OpenGL configuration and capabilities](graphics/opengl.md)

## Implementation reference

| Page | Mechanisms |
| --- | --- |
| [Modules and dependencies](architecture/README.md) | Direct project references, package versions and runtime requirements |
| [Engine internals](engine/structure.md) | Archetypes, migration, query caches, command playback and execution coordination |
| [Graphics internals and backend contracts](architecture/graphics.md) | Pooled command storage, retention, backend extension points and GL state caches |
| [Geometry algorithms](core/geometry/README.md#query-internals) | Wide intermediates, slab intersections and determinant tests |
| [Collision solver](game/README.md#contact-resolution-internals) | Pair collection, correction order and velocity response |

[C# style](csharp-style.md) defines source conventions.
