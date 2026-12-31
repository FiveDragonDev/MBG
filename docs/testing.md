# Test strategy

Run the complete suite from the repository root:

```sh
dotnet test MBG.slnx -c Release
```

Run the public-API world and real game-physics scenarios separately:

```sh
dotnet test modules/simulation/tests/MBG.Engine.Tests/MBG.Engine.Tests.csproj -c Release --filter Category=Integration
```

## Scenario coverage

`modules/simulation/tests/MBG.Engine.Tests/Integration` uses real implementations,
with a manual clock for deterministic execution:

- `WorldScenarioTests`: a seeded reference model checks deferred creation, payload
  copying, component and tag migrations, query refresh, multi-chunk traversal,
  destruction, stale handles, clear/repopulation, and writes during iteration.
  Separate scenarios exercise partial playback failure, cancelled batches,
  ticket ownership, recovery, and releasing query leases after exceptions.
- `PhysicsScenarioTests`: the production `AddPhysics` pipeline runs through the
  host and scheduler. An independently calculated discrete trajectory checks
  gravity-before-movement ordering, tag filtering, multiple chunks, and frame
  grouping. Box and circle bodies fall onto a static floor and remain at rest.

The world scenarios replace the old `EntityManagerTests`, `ChunkStorageTests`,
`WorldMigrationTests`, `QueryTests`, `CommandBufferTests`, `CreationAndSetTests`,
and `TagTests`. They assert observable outcomes rather than private fields,
specific storage locations, cache identity, or exact command representation.
This intentionally drops exhaustive low-level argument-validation checks and
the allocation checks in those files; it is not equivalent line/branch coverage.

Keep focused regression tests where the scenario layer is not a good substitute:
numeric boundary/oracle checks, archetype mask boundaries, migration rollback,
clock overflow, lifecycle cleanup, deferred-result lifetime, and graphics
resource ownership/error recovery. The graphics fake-backend tests do not
validate an actual OpenGL driver or rendered pixels.

## Adding tests

Prefer an externally observable failure and an independent expected result.
Extend a relevant scenario when the new behavior belongs to the same workflow;
do not combine unrelated checks just to reduce the test count. A small isolated
regression is appropriate for a difficult boundary or a previously fixed bug.
Passing consistently is not itself evidence that a test is redundant.

Randomized scenarios use fixed seeds and bounded workloads. When one finds a
failure, preserve the seed and reduce the failing sequence before fixing it.
