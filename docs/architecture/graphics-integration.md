# Graphics integration verification — 2026-12-31

[Contracts and migration](graphics.md) | [Rendering setup and loop](../../README.md#rendering-usage)

## Scope and fixes

The initial working tree was clean; no AGENTS.md was present. This was an integration
review of the existing ownership/command/pass architecture, without replacing it.

- Required shader texture slots were not validated at draw recording. Missing/null
  bindings now fail before native execution, with bindings reset for each pass.
- Multiple devices could manage the same GLFW context with independent, conflicting
  state caches. A second live device is now rejected. Separate contexts still work.
- Disposed windows remained in the window-system registry. They now unregister;
  system cleanup continues across failures and reports aggregated exceptions.
- GL allocation failures could publish buffer/texture wrappers because OpenGL reports
  errors rather than throwing managed exceptions. Creation now checks errors and
  deletes failed allocations. Sampler/VAO/FBO creation also checks native errors.
- Shader compilation now deletes its handle on every managed exception path, not
  only an unsuccessful compile status. Pipeline creation preserves both creation
  and temporary-shader cleanup errors instead of masking the original exception.
- FBO cleanup detaches ownership before native teardown, executes deletion even if
  unbinding fails, and runs again at backend shutdown for any remaining pass.
- Samplers and scissor state are initialized explicitly; caches drop managed buffer/
  layout references at shutdown. GLFW context/swap errors are surfaced.
- Known sampler/texture/ordered-update capability flags are enforced by the frontend.
- Documentation referenced removed namespaces, resize/static setup APIs, a nonexistent
  smoke flag and an absent graphics benchmark. The docs are corrected. A temporary,
  non-logging CPU benchmark was used for verification and then removed at the user's
  request; its measurements and methodology remain in this report and the linked CPU table.

## Automated checks

`dotnet build MBG.slnx -c Release` passed with zero warnings/errors.
`dotnet test MBG.slnx -c Release --no-build` passed all 197 tests:
Core 31, Engine 115, Graphics 43, OpenGL logic 8. The README frame loop was also
compiled in the temporary native project. Frontend tests exercise
deferred execution, unique retention, ownership transfer, cancellation, delayed
retirement, shared shaders, disposed attachments, upload snapshots, pooled-storage
reuse, shutdown and multiple cleanup errors. Additional regressions cover required
texture slots, failed Present/reacquisition, capability rejection, combined creation/
cleanup errors and execution + abort + multiple deletion failures.

OpenGL unit tests use injected state/uniform sinks. They verify options, mapping and
cache transitions; they do not establish driver correctness.

## Native scenarios actually executed

Environment: Windows 10.0.26300 x64, SDK 11.0.101/runtime 11.0.1,
AMD Radeon(TM) Graphics, ATI driver string `3.3.0 Core Profile Context 25.3.1.250220`.
Requested/actual GL 3.3 Core, forward-compatible debug context; depth 24, stencil 8,
MSAA 0, sRGB disabled. Desktop and driver were available.

A temporary project outside the repository used hidden GLFW windows and real GL,
with texture readback assertions. Its sources/build output were removed after use.
It checked:

- vertex/fragment compile failures, link failure, invalid pipeline bindings;
- shared program A → B → A with different texture mappings and red/green readback;
- masked color/depth writes → Clear → same pipeline, with pixel and depth-mask checks;
- odd-width RGB creation/update with readback, followed by drawing to check binding recovery;
- ordered vertex/index/texture uploads between draws;
- 20 resource churn cycles disposing vertex/index buffers, textures and samplers
  before Submit, then drawing with older live resources to verify VAO/binding recovery;
- public disposal of a recorded attachment and upload target before submission;
- two independent window contexts switching back and forth;
- recording while another context is current, without activating the recording
  device's context or calling the intercepted GL drawing/binding entry points;
- rejection of a second device for one context;
- incomplete FBO failure through the backend contract, AbortSubmission, then valid drawing;
- three presentation frames with Immediate mode;
- resize between recording and Submit, rejection before issuing work, then cancellation;
- device shutdown with live public resources/surface, followed by harmless wrapper disposal.

Buffer/texture native creation error paths were tested by temporarily forwarding
their real GL allocation calls with an invalid target. The driver produced errors;
the backend threw and `IsBuffer`/`IsTexture` confirmed deletion. This is native error
injection, **not an actual GPU out-of-memory test**. GL errors were checked at scenario
boundaries. No successful fake test is counted as native verification.

## Performance, current state only

There is no reproducible historical baseline. The [CPU table](graphics.md#cpu-recordingdispatch-measurements)
reports recording separately from non-logging fake dispatch. At fixed resource count,
warm allocation volume is independent of command count: recording 920 B/stream for
4 resources, 15,160 B for 103; submit 56 B. Wrappers, hash tables and retirement
delegates allocate. Cold pools and overlapping work can allocate more.

After warmup, 50,000 repeated 100-draw frames produced a 1,264 B post-full-GC heap
delta, including retained measurement probes; all 30 sampled transient objects were
collected. This tests bounded managed retention, not GPU memory or indefinite leak freedom.

### Native submission CPU timing

64×64 offscreen pass, one pipeline, two textures bound, one explicit sampler, one
vertex/index pair, repeated indexed triangle. Resource creation and recording excluded.
100 warmup passes; `glFinish` before and after each sample **outside** the timed region.
No Present, VSync or function interception inside timing. Reported time includes
driver overhead and possible stalls; it is not GPU duration or pure managed CPU work.

| Draws/stream | Samples | Submit µs/stream | Submit B/stream |
| ---: | ---: | ---: | ---: |
| 1 | 300 | 112.901 | 120 |
| 100 | 300 | 160.392 | 120 |
| 10000 | 30 | 1562.860 | 120 |

Single-process sample averages, not statistical guarantees. FBO creation/check/deletion
is included. These numbers must not be compared directly to fake-backend timings.

Separately, hidden-window Present wall time averaged 229.010 µs in Immediate mode
and 16,677.473 µs in VSync mode (5 warmups and 30 samples each, no rendering in this
measurement). This includes swap/compositor waiting; it is not Submit CPU time or
a guarantee for visible windows, other refresh rates or other drivers.

### Actual native state-call count

A separate instrumented submission forwarded selected OpenTK entry points to real
GL while counting calls. Warm existing bindings; 100 draws with repeated identical
texture binding, plus pass entry/exit:

| Native call | Count |
| --- | ---: |
| DrawElements | 100 |
| Uniform1i | 100 |
| BindFramebuffer | 3 |
| BindTexture | 4 |
| ActiveTexture | 2 |
| BindSampler | 2 |
| UseProgram / BindVertexArray / BindBuffer / VertexAttribPointer | 0 each |

Pass transitions reset texture/sampler bindings; the shared-program mapping is
intentionally reapplied per draw. There is no full-cache reset per draw. These counts
cover the listed entry points, not all GL calls or arbitrary workloads.

## Remaining limits / unverified scenarios

- Single GLFW thread, one surface per device, one device per context; no shared contexts.
- Indexed drawing only, vertex slot 0, one color attachment and optional depth;
  single-level 2D textures. No instancing, compute, render graph or raw-GL interop.
- Store DontCare permits discard but GL 3.3 currently retains contents. Stencil bits
  can be requested for the drawable, but no stencil pipeline operations are exposed.
- Real swap failure/device loss, actual native OOM, sRGB/MSAA/compatibility contexts,
  minimized-window behavior on other OSes and other GPU vendors were not tested.
  Present failure/cancellation and multi-error cleanup have deterministic fake coverage.
- GL errors are checked at allocation/setup boundaries, not after every draw/update.
  There is no general context-loss recovery. Externally changing owned GL state is unsupported.
- Repeated handle churn exercises deletion/cache invalidation; exact numeric handle
  reuse is chosen by the driver and was not forced or asserted.
- Native timings cover a fixed small resource set; unique-resource scaling and long-loop
  managed retention were measured with the fake backend, not a native GPU memory profiler.
