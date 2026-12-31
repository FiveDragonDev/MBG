# Graphics internals and backend contracts

[Documentation](../README.md) | [Rendering API](../graphics/README.md) | [Dependencies](README.md)

The graphics frontend validates resource ownership, command sequencing, ranges and
presentation generations. The backend implements native allocation, dispatch,
context access and synchronization. `MBG.Graphics` references neither Platform
nor native graphics packages.

## Main implementation components

| Source area | Responsibility |
| --- | --- |
| `Devices/GraphicsDevice` | Resource factories, submission preflight, dispatch and shutdown registry |
| `Resources/GraphicsResource`, `ResourceLifetime` | Public disposal and independent dependency/recording retention |
| `Pipelines` | Mutable builder, immutable description/layout and backend-owned pipeline |
| `Commands/CommandEncoder` | Recording validation, current bindings and resource deduplication |
| `Commands/CommandStorage` | Pooled records, resource table and upload staging |
| `Commands/CommandBuffer` | Single-use ownership of finished storage |
| `Rendering/PresentationSurface` | Exclusive acquisition and generation-scoped target validation |
| OpenGL `Devices` / `Resources` | Native state cache, context activation and resource implementations |

## Backend extension points

Construct `new GraphicsDevice(IGraphicsDeviceBackend)` to inject a backend; the
device owns it. Contracts are public and can be implemented in another assembly
without internal-access privileges.

| Contract | Obligations |
| --- | --- |
| `IGraphicsDeviceBackend` | Create resource/pipeline backends, advertise shader formats, validate access, expose command executor, retire work and wait idle |
| `IRenderCommandBackend` | Execute ordered pass, clear, viewport, binding and draw operations; clean up aborted submissions |
| `IBufferBackend` | Fixed byte capacity, binding role/update hint and bounded byte updates |
| `ITexture2DBackend` | Single-level image storage and bounded rectangular updates |
| `ISamplerBackend` | Immutable sampling resource |
| `IShaderProgramBackend` | Vertex/fragment program resource, selected through a pipeline |
| `IGraphicsPipelineBackend` | Backend implementation created from an immutable description and shader backend |
| `IPresentationSurfaceBackend` | Query drawable dimensions/depth/generation and present; independent of command submission |

`ValidateAccess` must check thread and device availability without activating a
context or mutating native state. Recording therefore performs no native work.
Activate native state at actual allocation/update/deletion/execution boundaries.
A submitted pass dispatches synchronously through its end, without application
callbacks or context switches between commands.

Backend buffer APIs receive bytes, not generic element types. The frontend performs
checked element-to-byte conversion. Update methods must consume/copy spans before
returning; asynchronous native upload implementations need their own completion-
managed memory and cannot retain frontend staging spans.

## Command representation

The encoder stores value-type `CommandRecord` entries in an ArrayPool-backed
stream. A `CommandKind` selects typed payloads for clear colors, viewports,
bindings, updates and indexed draws. Pass records also reference immutable pass
descriptions. Arrays containing managed references are cleared on return.

Draw packets capture the current pipeline and vertex/index bindings. Texture,
sampler, clear, viewport and pass operations remain explicitly ordered commands.
There is no sorting that changes application order. Records use ordinary fields
rather than an unsafe packed union: unused payload space keeps dispatch simple.

A separate pooled resource table contains unique `ResourceLifetime` entries.
Records store table indices, not public wrappers. An encoder-local dictionary
deduplicates resources; execution resolves backend objects from the retained
lifetimes. Disposed public wrappers therefore cannot invalidate existing packets.
Ordered uploads copy bytes into separate pooled staging storage.

## Finish, dispatch and release

`Finish` transfers the same storage object to a command buffer, without copying
the stream or retaining resources again. Arrays grow geometrically while recording.
The storage object itself is not pooled, preventing an old public buffer from
referring to another recording's rental.

Submission first checks ownership/device/frame state. On success it marks the
buffer terminal and detaches storage before dispatch. CPU command and staging
arrays return after synchronous dispatch ends, including failure. Resource
retention transfers separately to a backend retirement callback.

`RetireSubmission(Action release)` takes ownership of an exactly-once callback
after successful or partial execution. Invoke it on the owning device thread
when frontend retention is no longer needed. Even if retirement throws, the
backend must invoke or retain the callback. The default immediate release suits
synchronous APIs or deletion semantics that preserve already issued work.

`WaitIdle` must drain native work and retirement callbacks before shutdown releases
public owners. Cleanup should continue through recoverable failures and report
them afterwards. Reference release detaches tables before deleting entries and
returns rentals in finally paths. See [lifetime states](../graphics/lifetimes.md).

## Presentation validation

A drawable snapshot contains width, height, generation and depth availability.
The generation changes on resize/recreation, including a return to the original
size. Submission checks all presentation passes before issuing any commands;
Present checks again. Frame targets cannot silently address a new acquisition.

Acquisition and presentation are not atomic with operating-system resize events.
Callers cancel and re-record invalidated work. Offscreen/upload-only submissions
do not require presentation. Presentation is not GPU completion.

## OpenGL state cache

One device exclusively manages one context. The backend owns one VAO and caches
its current vertex layout and buffers rather than accumulating a VAO per layout.
Changing layout/vertex buffer rebuilds attribute pointers; index binding changes
the VAO's element binding independently. Consecutive compatible draws reuse native
state without unbinding the VAO and array buffer afterwards.

Color/depth write masks are cached separately: clear enables writes and the next
draw restores pipeline masks even when the pipeline is unchanged. Buffer uploads
use CopyWriteBuffer so vertex-input state stays intact. Texture uploads restore
temporary texture bindings and unpack alignment without corrupting draw caches.
Deletion invalidates cached resource identities so reused GL handles do not
produce stale matches.

GL sampler uniforms belong to a program, but input mappings belong to a pipeline.
Pipeline creation resolves input locations; every draw reapplies its full mapping.
Switching A → B → A therefore works when pipelines share a program but use different
slots. Texture/sampler caches reset at pass entry.

Offscreen passes create a transient FBO, check completeness, and restore framebuffer
zero/delete the FBO at pass end or abort. GL submission references are released
after dispatch because native deletion preserves storage needed by issued work.
There are no per-resource retirement fences or frame-delay heuristics; shutdown
waits with `glFinish`.

## Allocation characteristics

Command count growth uses pooled arrays; repeated bindings retain a unique resource
once rather than once per draw. Wrappers, the storage object, resource dictionaries
and retirement delegates still allocate. Cold pools, capacity growth and overlapping
work can allocate additional arrays. This is not a zero-allocation API.

For functional checks and their scope, see [build and verification](../getting-started.md#what-the-tests-exercise).

Source: [frontend](../../modules/graphics/src/MBG.Graphics),
[OpenGL](../../modules/graphics/src/MBG.Graphics.Backend.OpenGL).
