# Graphics backend contracts

[Documentation index](../README.md) | [Windows and events](../platform/README.md)

`MBG.Graphics` references neither Platform nor any native graphics package. Its
public API describes resources and ordered rendering operations. A backend is
injected using `new GraphicsDevice(IGraphicsDeviceBackend)` and owned by that device.
Implementations in external assemblies need no `InternalsVisibleTo` access.

## Responsibilities

- `GraphicsDevice`: resource creation, ownership and command-buffer submission.
- `GraphicsPipelineBuilder`: mutable fluent configuration and build.
- `GraphicsPipelineDescription`: immutable creation snapshot, with no native ownership.
- `PipelineLayout`: immutable shader texture input name → texture/sampler slot mapping.
- `CommandEncoder`: pass sequencing, bindings, draw validation and deferred recording.
- `CommandBuffer`: immutable, single-use recorded operations and resource references.
- `PresentationSurface`: integration-owned drawable and exclusive frame acquisition.
- `PresentationFrame`: single-use presentation/cancellation and a frame-scoped `ColorTarget`.
- `RenderPassDescription`: color/depth attachments and load/store intent.
- `IGraphicsDeviceBackend`: access validation, shader-format support, resource
  creation, command executor and retirement, independent of presentation.
- `IRenderCommandBackend`: ordered execution of submitted pass/clear/viewport/draw operations.
- `IBufferBackend`: fixed byte capacity, binding role/update hint and bounded byte updates.
- `ISamplerBackend`: independent filtering/addressing resource.
- `ITexture2DBackend`: single-level texture storage and rectangular byte updates.
- `IShaderProgramBackend`: backend-owned vertex/fragment program resource. There is
  no public `Use` operation; shaders are selected through a pipeline.
- `IGraphicsPipelineBackend`: backend-owned compiled pipeline or equivalent state.
   Pipeline creation receives an immutable description and a backend shader object.

The frontend validates ownership, disposal, draw ranges and frame sequencing.
The backend validates native capabilities and implements synchronization. Commands
may execute immediately or be recorded for submission. `ValidateAccess` checks the
owning thread/device state and must not activate a native context or change native
state. Recording and resource validation therefore require no native calls.
Backends activate their context at actual execution boundaries: resource creation,
updates, pipeline input resolution, deletion, submission (`BeginRenderPass`), presentation
and device shutdown. A submitted pass executes synchronously through `EndRenderPass`,
without application callbacks or context switches between its commands.

## Frame and lifetime

Create a surface with `graphics.CreateSurface(device, window)`. The current GL adapter
supports one surface on its original window/context, without context sharing.
`surface.TryAcquireFrame(out frame)` queries actual framebuffer dimensions in integration;
zero-sized or minimized windows return false. A second acquisition requires terminating
the first frame. `frame.ColorTarget` is a capability valid only for that acquisition.
`frame.Present()` is single-use, even after a native presentation failure. It is allowed
without drawing or submitting (contents are then unspecified). `frame.Dispose()` is
idempotent cancellation: issued work is not rolled back; unsubmitted work is stale.
Present does not signal GPU completion or release submission retention.

`Submit` accepts upload-only, offscreen-only and mixed command buffers, with any number
of submissions before presentation. Empty buffers are valid. Each buffer is single-use
after execution starts. `Finish` requires only that no pass remains open.
An encoder supports sequential passes, never nested passes. Each pass resets bindings
and defaults its viewport to attachment dimensions. Recording makes no native calls.

The drawable snapshot includes size and generation. GLFW increments generation on
framebuffer-size events, including resize-away-and-back. Submission preflights **all**
presentation passes before issuing any commands; Present also rechecks the drawable.
Resize/minimization invalidates the acquired snapshot: cancel, acquire and re-record.
Old work cannot silently target a new acquisition. Do not process window events between
acquisition and presentation in the ordinary loop. Native OS changes observed by the
drawable query are rejected; there is no atomic OS resize/present transaction.

```text
surface idle --TryAcquireFrame--> acquired frame + generation-scoped ColorTarget
                  | false: minimized/zero drawable
acquired --record pass(es)--> Finish --> Submit [repeat as needed]
acquired --Present once / Dispose(cancel)--> surface idle; old target invalid
device --Submit(upload/offscreen)--> retirement (no surface required)
device Dispose --> cancel frames/CPU work --> WaitIdle --> resources --> backend
```

### Offscreen passes

```csharp
using var device = graphics.CreateDevice(window);
using var surface = graphics.CreateSurface(device, window);
using var offscreen = device.CreateTexture2D(new Texture2DDescription(256, 256, TextureFormat.RGBA8)
{
    Usage = TextureUsage.RenderTarget | TextureUsage.Sampled
});
while (window.IsOpen)
{
    windows.ProcessEvents();
    if (!window.IsOpen) break;
    if (!surface.TryAcquireFrame(out var acquired)) { windows.WaitEvents(); continue; }
    using var frame = acquired;
    using var encoder = device.CreateCommandEncoder();
    encoder.BeginRenderPass(new RenderPassDescription(offscreen)
    {
        ColorLoad = AttachmentLoadOperation.Clear, ClearColor = new(0.1f, 0.2f, 0.4f, 1)
    });
    encoder.EndRenderPass();
    encoder.BeginRenderPass(new RenderPassDescription(frame.ColorTarget)
    {
        ColorLoad = AttachmentLoadOperation.Clear
    });
    encoder.SetPipeline(pipeline); // Declares texture input at slot 0.
    encoder.SetTexture(0, offscreen);
    encoder.SetVertexBuffer(0, vertices);
    encoder.SetIndexBuffer(indices);
    encoder.DrawIndexed(indexCount);
    encoder.EndRenderPass();
    using var commands = encoder.Finish();
    device.Submit(commands);
    frame.Present();
}
```

Create textures with `TextureUsage.RenderTarget` (and `Sampled` to sample later).
`new RenderPassDescription(texture)` uses a color texture; optional `DepthTexture`
must be `Depth32Float` with matching dimensions and render-target usage. Color must
be a color format. All texture attachments currently have one level and one sample;
there are no mixed-sample attachments or resolve operations. Presentation passes may
opt into the drawable's depth using `UseSurfaceDepth`; mixing drawable color with a
texture depth attachment is rejected. Depth-enabled pipelines require pass depth.

`ColorLoad`/`DepthLoad`: Load preserves contents, Clear uses ClearColor/ClearDepth,
DontCare makes no preservation promise. Store preserves results; DontCare permits
discard (GL 3.3 currently retains them). Existing `Clear` clears color and declared
depth to 1, ignoring pipeline write masks. Sampling a current color/depth attachment
is rejected, even if a particular draw might not read the slot. A following pass can
sample the preceding offscreen result without an explicit barrier in this GL backend.

Attachments are retained in the same unique resource table as draw resources and
survive public Dispose after recording. GL creates/checks a transient FBO during
execution, restores framebuffer 0 and deletes the FBO at pass end or submission abort.
There is no FBO cache retaining attachments. Texture/sampler caches are reset at pass
entry; render-state write masks are restored for load clears and subsequent pipelines.

Dispose frame/work/resources, then surface, device, window, window system. Device shutdown
also cancels forgotten active surfaces/frames. Calls are single-threaded.
Use `using` for both encoders and command buffers, including when submission might
be skipped. Recording retains storage, not a copy of buffer contents or pixels.

### Public disposal and dependencies

Each public wrapper owns one internal lifetime reference. `Dispose` releases that
owner and permanently rejects new bindings and updates through
that wrapper. Existing bindings/commands remain valid. Read-only metadata remains
readable. There are no public reference-count operations and no finalizers making
native calls.

A pipeline always retains its shader lifetime, independently of the shader wrapper.
`WithShader` borrows the caller's public program without taking its public ownership.
Disposing either of two pipelines sharing a program cannot break the other.
For source-built pipelines the temporary program wrapper releases its owner after
pipeline creation (or failure). The same dependency rule applies in both cases.
Shader binding configuration is supplied through `WithBindingLayout` before Build.
There are no mutable shader/pipeline binding setters. A description only borrows a
public shader wrapper: it must be alive when creating another pipeline from that
description. Holding the description does not retain native resources. Existing
pipelines keep their own native dependency even after that wrapper is disposed.

### Recorded work and cancellation

An encoder retains each unique resource once when bound, even across repeated draws.
`Finish` transfers these references to the command buffer and clears encoder data.
Disposing an unfinished encoder cancels recording. Disposing an unsubmitted command
buffer cancels its commands. Both operations are idempotent and clear CPU references.
Successful submission and partial execution failure are terminal: neither can be
replayed. CPU command arrays are returned even on failure; resources transfer to native
retirement. An execution error is rethrown, or aggregated with a retirement error.
Execution is not transactional; a subsequent submission begins a fresh pass.

Recording validation errors leave the encoder usable (or explicitly disposable).
Invalid `Finish` does not seal it. Submission preflight errors (foreign device,
device unavailable, stale frame/generation) issue no work and do not consume the
command buffer. Stale work must be disposed and re-recorded. Shutdown cancels it.

### Native retirement and shutdown

`IGraphicsDeviceBackend.RetireSubmission(release)` takes ownership of an exactly-once
callback after successful **or partial** execution. A backend with asynchronous native
dependencies queues this callback until safe, on the owning device thread. If it
throws, it must still invoke or retain the callback. CPU command storage is already
cleared; this callback owns the transferred resource references. The default releases
immediately, suitable for synchronous backends or APIs whose deletion preserves
issued native work. Resource backend `Dispose` is called exactly once when the last
owner/dependency/recorded/native retention is released; it means eligibility for
destruction, with physical destruction governed by the backend API.

OpenGL releases submission references immediately after CPU execution ends, including
on failure. GL knows about already issued draws and preserves their required storage
after `glDelete*`, but knows nothing about a deferred CPU stream: encoder and command
buffer references protect that stream. At zero references deletion runs on the owner
thread with the context made current, invalidating VAO/binding caches first. There are
no per-resource fences, frame-delay heuristics or retirement queues for OpenGL.
`Present` is not GPU completion. Shutdown uses `glFinish`.

Device shutdown first rejects new work, cancels registered unfinished encoders and
unsubmitted buffers (including objects forgotten by the caller), then calls backend
`WaitIdle` to drain native work and retirement callbacks, releases remaining public
owners, and disposes the backend last. Dependency references enforce pipeline-before-
shader destruction regardless of registry iteration order. Registries track shutdown
and diagnostics without adding reference counts. Recoverable cleanup exceptions are
collected while remaining cleanup proceeds, then reported as an aggregate. Backends
must likewise finish their cleanup and retirement callbacks when reporting errors.
After shutdown wrappers report `IsDisposed`; operational calls throw, while repeated
`Dispose` is harmless. No automatic GC cleanup is promised before device shutdown.

| Transition | Retention / terminal state |
| --- | --- |
| Resource creation | One public owner |
| Pipeline creation | One shader dependency per pipeline |
| First bind in encoder | One reference per unique resource |
| Public Dispose | Owner released; new use forbidden |
| Finish | Encoder references transferred to command buffer |
| Encoder/buffer cancellation | CPU data cleared; references released |
| Submit / partial failure | Single-use terminal; CPU data cleared; references transferred to backend retirement |
| Retirement callback | Native-work references released |
| Last reference released | Backend resource Dispose exactly once; API controls physical deletion |
| Device Dispose | Cancel, drain, release owners, dispose backend; aggregate errors |

`BlendState.AlphaBlend` uses straight alpha (source alpha / one minus source alpha
for RGB, one / one minus source alpha for alpha). Opaque disables blending.
Depth presets use a less-than comparison; ReadOnly disables depth writes, Disabled
disables both testing and writes. Custom depth states select the comparison and write
enable independently; writing requires testing (use Always for unconditional writes).
`Clear` clears all color channels and depth (to 1), regardless of pipeline write masks.

## Pipeline creation and immutable layouts

```csharp
using var pipeline = device.CreateGraphicsPipeline()
    .WithShaders(vertex, fragment)
    .WithLayout(Vertex.Layout)
    .WithBindingLayout(new PipelineLayout(new TextureBinding("image", 0)))
    .WithBlendState(BlendState.AlphaBlend)
    .WithDepthState(DepthState.Disabled)
    .Build();
```

The separate `WithVertexShader` / `WithFragmentShader` methods remain available.
Existing fluent chains need no mechanical changes except explicitly typed
`GraphicsPipelineDescriptor` variables becoming `GraphicsPipelineBuilder`.
Defaults are Opaque, DepthDisabled, CullNone, counter-clockwise front face,
Triangles, and an empty binding layout. Blend descriptions support separate RGB/alpha
factors and operations plus a color write mask. Rasterizer descriptions select
front/back/no culling and front-face winding. Indexed Triangles, TriangleStrip,
Lines, LineStrip and Points are implemented by OpenGL; no adjacency or patch draws.
Known device feature and slot/attribute limits are checked before native creation;
OpenGL additionally checks supported vertex formats; depth availability is pass-dependent.

`builder.ToDescription()` returns a reusable immutable snapshot; use
`device.CreateGraphicsPipeline(description)` to instantiate it. Descriptions can also
be constructed directly from a vertex layout and either two shader codes or a program.
Layouts copy input arrays and expose read-only views. States are immutable records.
Changing a builder never changes earlier descriptions or pipelines. Every Build creates
a new pipeline; source-based builds create independent programs, whereas WithShader
explicitly shares one program. No implicit program or global pipeline cache exists.

### Shared program and binding contract

```csharp
using var program = device.CreateShaderProgram(vertex, fragment);
var layout = new PipelineLayout(new TextureBinding("image", 0));
var builder = device.CreateGraphicsPipeline().WithShader(program).WithLayout(Vertex.Layout);
using var opaque = builder.WithBindingLayout(layout).Build();
using var transparent = builder.WithBlendState(BlendState.AlphaBlend).Build();
using var otherSlot = builder
    .WithBindingLayout(new PipelineLayout(new TextureBinding("image", 1)))
    .Build();
program.Dispose(); // All three pipelines remain usable.
```

**Mapping is pipeline-dependent state.** GL sampler uniforms physically belong to
the program, so the backend resolves locations at pipeline creation and reapplies
the complete selected mapping before every draw. A → B → A restores A even if B
uses the same program with different slots. Creating B does not change A's mapping.
Compatible layouts may share the same immutable layout instance; different mappings
may share the program as well. This small, explicit per-draw update avoids a second
program-compatibility/cache mechanism. Runtime texture and sampler objects remain
separate commands: `SetTexture(slot, texture)` and `SetSampler(slot, sampler)`.

Names use ordinal case-sensitive matching. Duplicate names or slots are rejected
(including identical duplicate declarations); slot aliasing is not supported.
Every active scalar `sampler2D` must be declared. Missing, misspelled or compiler-
optimized inputs are errors, rather than silently ignored declarations. Sampler
arrays and other sampler types are not supported. An empty layout is valid for a
program with no active samplers. Shader compilation/linking enforces stage limits;
layout creation checks combined texture-unit indices. Failed resolution releases a
temporary source-built program and leaves a caller-owned shared program available.

## Shaders and platform integration

`ShaderCode` carries an explicit GLSL/HLSL/SPIR-V/DXIL format, copied code bytes and
entry point. Backends advertise supported formats and reject incompatible input.
The current OpenGL implementation supports GLSL with entry point `main`. Other
formats are extension contracts, not implementations or automatic translators.

Platform creates GLFW windows with `GLFW_NO_API` by default, suitable for adapters
that create their own native surfaces. Its optional native-window configuration
callback allows an adapter to request the client API it needs before window creation.
`GLFWWindow.Handle` is borrowed and validates thread/lifetime access. An adapter
can use GLFW native APIs to obtain OS-specific handles; general rendering code does
not consume this handle. OpenGL hints, function resolution, context activation and
buffer swapping live exclusively in `MBG.Graphics.Backend.OpenGL`.

Application composition and GLSL shader assets select OpenGL in the demo.
The rendering loop uses the common API.

### OpenGL configuration and device information

```csharp
using MBG.Graphics.Backend.OpenGL;
using MBG.Platform.Windowing;

var graphics = new OpenGLBackend(new OpenGLOptions
{
    RequestedVersion = new Version(3, 3),
    Profile = OpenGLProfile.Core,
    ForwardCompatible = true,
    DepthBits = 24,
    StencilBits = 8,
    Samples = 0,
});
using var windows = graphics.CreateWindowSystem();
using var window = windows.CreateWindow(new WindowCreateInfo
{
    Title = "MBG", Width = 800, Height = 600,
});
using var device = graphics.CreateDevice(window);
Console.WriteLine(device.Information);
using var surface = graphics.CreateSurface(device, window);
```

Options are immutable, validated by the backend constructor before native
initialization, and held per backend instance. `RequestedVersion` is a major/minor
desktop GL version >= 3.3: GLFW gets exactly that request, in **one attempt**.
There is no retry/fallback. Device creation accepts an actual version equal to or
greater than the request, but rejects a lower version. Profile, debug flag and
forward-compatible flag must match exactly. Compatibility profile requires
`ForwardCompatible = false`. OS/driver restrictions can still reject valid options.

Depth/stencil bits are minimum requirements (zero means no requirement). Samples
is zero for disabled MSAA, or a minimum >= 2. `SrgbCapable = true` requires sRGB
default-framebuffer encoding and enables framebuffer sRGB conversion; false does
not require linear encoding but disables conversion. MSAA is enabled only when
requested. GLFW framebuffer hints are preferences, so the backend checks actual
attachment sizes/encoding and sample count before allocating its VAO. A driver
that ignores a hint is rejected with requested and actual settings in the error.
An incompatible window remains caller-owned and must be disposed normally.
Failed device creation restores the previous current context.

`GraphicsDevice.Information` is an immutable driver/implementation snapshot;
external backends may return null until they implement this optional contract.
It exposes actual GL/GLSL strings, vendor, renderer, texture-size, combined texture
unit and vertex-attribute limits. These are driver limits, not promises that every
shader stage can use all combined texture units. `ImplementedFeatures` lists only
MBG's indexed topologies, single-level 2D textures, blending and depth testing,
samplers and ordered resource updates.
Compute, instancing and double vertex inputs are not enabled by
a newer context. Cast to `OpenGLDeviceInformation` for numeric context version,
profile, context flags, framebuffer properties and driver debug-output support.
Shader source, including `#version`, is passed unchanged to the driver.

With `DebugContext = true`, GL 4.3 or `GL_KHR_debug` enables synchronous debug
output to `System.Diagnostics.Trace`. The delegate stays rooted until unregistered
at device disposal (or failed initialization). Debug extensions are not required
for ordinary rendering; a debug context without KHR/core output remains usable.

The old static `GLGraphicsDevice.ConfigureWindow/CreateGLDevice` pair is removed.
The primary API is
`OpenGLBackend`. Advanced composition can pass **that instance's** `ConfigureWindow`
to `GLFWWindowSystem` and later call its `CreateDevice`; no global options exist.

The present scope is one GL surface per device, sequential presentation/offscreen passes,
vertex buffer slot 0 and the indexed topologies above. Multiple queues, compute dispatch,
instanced drawing, render graphs and multi-window context sharing are not exposed.

## Textures

`CreateTexture2D(new Texture2DDescription(width, height, format), data)` creates a
single-level 2D texture. Formats are unsigned normalized `R8`, `RG8`, `RGB8` and
`RGBA8`, plus `Depth32Float` (32-bit float depth). Data contains tightly packed rows with no padding, in channel order;
its size must exactly match the dimensions and format. Empty creation data
allocates uninitialized storage. No row flipping or color-space conversion occurs.
OpenGL treats the first supplied row as the bottom row.

Filtering (`Nearest` / `Linear`, default `Linear`) applies to both minification and
magnification. Addressing (`Repeat`, `ClampToEdge`, `MirroredRepeat`, default
`Repeat`) applies to both axes. These settings are immutable in `SamplerDescription`,
used by `device.CreateSampler(description)`, and bound with `encoder.SetSampler(slot, sampler)`.
One texture can be used with different samplers in different slots or draws.
Samplers participate in the same unique retention/disposal model as textures.
Each pass resets samplers: an unset slot or `SetSampler(slot, null)` means Linear/Repeat.
GL uses sampler objects for explicit samplers; sampler 0 uses fixed texture defaults,
so default behavior requires no hidden sampler allocations. Deletion invalidates the sampler cache.
The convenience texture overload accepts dimensions/format/data only; the old sampling
arguments are removed. A descriptor exposes only implemented single-level linear formats.
`texture.Update(data)` replaces the whole image; `Update(data, x, y, width, height)`
replaces a bounded rectangle with tightly packed rows. Updates execute immediately;
binding retains the resource, not a copy of its pixels. `encoder.UpdateTexture` instead
copies its source at recording time and executes at its position in the stream.

Declare the named shader input in the pipeline's immutable binding layout,
then record `encoder.SetTexture(0, texture)` before drawing.
Bindings persist for subsequent draws in that pass; passing `null` unbinds a slot.
Each pass starts with empty texture bindings. Ownership and resource lifetime are
checked in the same way as buffers. Known texture-size and texture/sampler-slot limits
are checked by the frontend before native execution; backends also validate native limits.

```csharp
using var texture = device.CreateTexture2D(1, 1, TextureFormat.RGBA8,
    new byte[] { 255, 255, 255, 255 });
using var sampler = device.CreateSampler(new() { Filter = TextureFilter.Nearest });
// Pipeline was built with new PipelineLayout(new TextureBinding("image", 0)).
// Inside the render pass, with pipeline and buffers bound:
encoder.SetTexture(0, texture);
encoder.SetSampler(0, sampler);
encoder.DrawIndexed(indexCount);
```

In GLSL 3.3 declare `uniform sampler2D image;` and sample it with
`texture(image, uv)`. The input must be active in the linked shader.
Draws retain their pipeline and therefore its immutable mapping. Texture slots used
by a draw must be bound by the caller; `DrawIndexed` rejects missing or explicitly
unbound required slots during recording. A new pass starts with empty bindings.

## Buffer and draw ranges

`CreateBuffer<T>(usage, data)` copies unmanaged elements into backend storage.
`CreateBuffer<T>(usage, elementCount, updateHint)` allocates without an initial array.
Zero capacity is valid; only empty updates at offset zero fit it. Contents of capacity-only
allocations are undefined. Byte capacity is checked `elementCount * sizeof(T)` and must
fit an `int`; negative counts/offsets and arithmetic overflow are rejected before allocation.
`BufferUsage` retains its existing meaning of binding role (Vertex or Index only).
The independent `BufferUpdateHint` is Static (default), Dynamic, or Streaming; both
creation overloads accept it. No uniform/storage roles or implicit resizing are exposed.
Backend creation and updates use byte sizes/offsets and byte spans, never a generic
element type; `Buffer<T>` alone performs checked element-to-byte conversion.
Bind a vertex buffer with `SetVertexBuffer(0, buffer)` and an index buffer with
`SetIndexBuffer(buffer)`. Index elements must be `ushort` or `uint`.
`DrawIndexed(indexCount, indexOffset)` measures both arguments in index elements,
not bytes. Both must be non-negative and the selected range must fit the index
buffer. The OpenGL backend converts the offset to bytes and uses the pipeline topology.
`buffer.Update(data, elementOffset)` replaces an existing element range without
resizing; an update outside `ElementCount` is rejected. Offsets are in elements.

The vertex element size must equal the pipeline layout's stride. Draw validation
does not scan index values to verify that each referenced vertex exists; supply
indices within the vertex buffer's element range.

### Immediate and ordered updates

```csharp
using var vertices = device.CreateBuffer<float>(BufferUsage.Vertex, 1024, BufferUpdateHint.Dynamic);
vertices.Update(new float[] { 1, 2 }, elementOffset: 4); // Executes now; byte offset 16.

// With a pipeline/index buffer and vertices bound inside a presentation pass:
encoder.UpdateBuffer(vertices, new float[] { 3, 4 }, elementOffset: 4);
encoder.DrawIndexed(3);
encoder.UpdateBuffer(vertices, new float[] { 5, 6 }, elementOffset: 4);
encoder.DrawIndexed(3);
encoder.UpdateTexture(texture, new byte[] { 255, 0, 0, 255 });
```

Immediate updates consume the caller's span during the call, independently of any
unsubmitted recordings. They do not capture versions for earlier recorded draws.
Ordered updates copy spans into owned pooled byte arrays when recorded. Mutating or
releasing the source afterwards is safe. Updates are permitted before, inside and after
any render pass; Finish requires all passes to have ended. Upload-only streams are valid. Stream
order is preserved, so the two draws above observe different versions. Targets are
retained even after public Dispose; new updates through a disposed wrapper are rejected.
No recording operation invokes GL. Recording itself does not imply GPU completion.

Reference-free typed update payloads index a separate pooled staging table. Cancellation
returns all staging rentals. Submit returns them after synchronous dispatch, including
partial failure, independently of resource retirement. Backend update methods must
consume/copy each span before returning; asynchronous implementations must own their own
completion-managed upload memory and may not retain these spans.

GL 3.3 allocates using `BufferData` with StaticDraw/DynamicDraw/StreamDraw hints.
Partial writes and Static/Dynamic full writes use synchronized `BufferSubData`.
A nonempty full Streaming rewrite first orphans with `BufferData(size, null, StreamDraw)`,
then uploads with `BufferSubData`; the handle/capacity stay fixed. GL preserves storage
needed by earlier draws. Empty writes do nothing. No unsynchronized overwrite,
persistent mapping, background upload thread or per-resource fence is required.
Texture updates use ordered `TexSubImage2D`, unpack alignment 1, tightly packed rows
(including odd-width RGB rows), with binding/alignment restored afterwards. Texture
storage has max level 0. Hints express intent and do not guarantee performance or prevent
driver stalls. OpenGL advertises Samplers and OrderedResourceUpdates in its feature snapshot.

## Vertex layouts

Use an unmanaged sequential struct for each vertex and compute field offsets
with `Marshal.OffsetOf<T>()`, as in the demo. `VertexLayout.For<T>(attributes)`
uses `Unsafe.SizeOf<T>()` as the stride. Attribute locations must be unique and
each attribute must fit inside the stride. The layout copies the attribute array.

The OpenGL backend checks attribute locations against the device limit and rejects
`F64` formats. Integer formats use integer attribute pointers; normalized integer
formats convert to floating-point shader inputs. Match shader input locations and
types to the layout. Although layouts can carry an instance divisor, `DrawIndexed`
rejects any nonzero divisor.

## Recording and execution internals

The encoder stores `CommandRecord` value types in an `ArrayPool`-backed stream.
Each record has a `CommandKind` tag and typed value payloads for viewport/dimensions,
clear color, texture/sampler binding, staged update or indexed draw. Pass records additionally
reference immutable descriptions; pooled arrays clear these references on return. There is no
per-draw object allocation or recording closure. The representation
uses ordinary fields rather than an unsafe packed union; unused payload fields trade
space for simplicity. Add a kind, payload and dispatcher case for a new operation.

A separate pooled resource table contains unique `ResourceLifetime` entries. Payloads
hold stable integer indices into that table (`-1` means an unbound texture). An
encoder-local dictionary deduplicates lifetimes; it is cleared at close. Execution
resolves backend objects from lifetimes, never from disposed public wrappers.
Pipeline layout metadata is kept for recording validation independently of its wrapper.
Binding retains storage, without copying buffer contents or texture pixels.

`SetPipeline` and buffer bindings update encoder state; each draw stores a binding
snapshot. Separate backend bind commands were considered, but draw packets directly
fit the existing OpenGL state cache and preserve its restoration of depth writes after
`Clear`, even for the same pipeline. Texture/clear/viewport/pass operations remain
explicit ordered commands. There is no sorting or batching that changes order.

`Finish()` passes the **same storage object** to the buffer, with no stream/table copy
or second retention. The encoder drops storage access and becomes terminal. Arrays
grow geometrically during recording; growth copies only the active prefix. The storage
object itself is not pooled, so old public buffers cannot refer to a new rental.

Ownership and release points:

- Unfinished encoder cancellation or unsubmitted buffer disposal returns command
  arrays and releases all table entries, returning the resource array in `finally`.
- Submit detaches storage and marks the buffer terminal before executing. The command
  array is returned in `finally` **after synchronous CPU dispatch stops**, including a
  partial execution error. No backend retains a reference to that array.
- The resource table remains owned by a single retirement callback until the backend
  invokes it. Cleanup detaches the table before releasing entries, continues across
  deletion errors, and returns its array in `finally`. Managed-reference arrays are
  cleared in full on every pool return, including growth. Dispose cannot release
  resources already transferred to retirement.

Bound buffer contents remain live until submission; explicit recorded updates own snapshots.
Target dimensions are captured at
`BeginRenderPass`; presentation snapshots are revalidated before submission. Public disposal usage remains `using`
for encoders, buffers and resources; no public Reset or reusable buffer is introduced.

### CPU recording/dispatch measurements

These integration measurements used a temporary standalone harness with a non-logging
fake backend, `Stopwatch.GetTimestamp` and `GC.GetAllocatedBytesForCurrentThread`.
Tiered compilation was disabled. The harness was removed after verification;
the results and methodology are retained here.
Each case warms up 1000 complete record/submit/present cycles. Resource creation is
outside measurement. Recording includes encoder creation, bindings, Finish and encoder
Dispose. Submit includes CPU dispatch and immediate retirement; presentation and terminal
buffer Dispose are outside timed regions. Each draw is preceded by one texture binding
(stream length = 2 * draws + 2). Unique resources count pipeline, vertex/index buffers
and textures; the pipeline's shader dependency is not a separate table entry.

Current integration run (2026-12-31): .NET 11.0.1, Windows 10.0.26300, x64, Release.
The previously documented harness was absent from the repository. Earlier numbers
are not a reproducible baseline.

| Draws | Unique resources | Iterations | Record µs/stream | Record B/stream | Submit µs/stream | Submit B/stream |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 4 | 10000 | 1.542 | 920 | 0.303 | 56 |
| 100 | 4 | 10000 | 19.420 | 920 | 5.090 | 56 |
| 100 | 103 | 10000 | 30.945 | 15160 | 6.045 | 56 |
| 10000 | 4 | 1000 | 2017.664 | 920 | 486.756 | 56 |
| 10000 | 103 | 1000 | 2257.479 | 15160 | 527.351 | 56 |

These are single-process sample averages, not statistical performance guarantees or
an old/new speedup comparison. Timing is sensitive to scheduling, CPU frequency and GC;
separate runs on this machine showed substantial timing variation.
The observed allocation volume stays constant with command count at fixed resource
count after pool warmup. Unique-resource dictionary growth still allocates; so do
encoder/storage/buffer wrappers and the one retirement delegate per submission.
Cold pools, capacity growth, overlapping in-flight work and pool eviction can allocate
arrays. This is not a zero-allocation API. The fake backend measures CPU recording and
dispatch overhead only, **not GPU rendering or real OpenGL execution costs**.
An additional 50,000-cycle test collected all 30 sampled encoder/buffer/frame/target/
temporary-texture/pass objects after full GC. Managed heap delta was 1,264 bytes,
including the growing weak-reference probe list. This bounded observation is not
a proof of leak freedom. Native measurements and their methodology are in the
[integration report](graphics-integration.md).

### OpenGL context and state ownership

Each OpenGL backend exclusively manages the GL state of its window context; use
one device per context (a second live device is rejected). Switching to another device/context does not invalidate
either device's cache. The borrowed platform window handle is not a graphics raw
GL interop contract. No such interop API currently exists: externally mutating the
backend's context state is unsupported. A future interop entry point must explicitly
invalidate cached state before rendering resumes.

The device owns one VAO and caches only its current vertex layout and buffer
objects. Layout identity includes immutable stride and attribute offsets/formats;
the current API has no separate vertex-buffer base offset. Changing the layout or
vertex buffer rebuilds attribute pointers. Changing the index buffer updates the
VAO's element binding independently. `VertexAttribPointer` captures the array
buffer binding as required by GL 3.3. Identical consecutive draws reuse the VAO,
program, blend/depth state and bindings, without unbinding VAO/ArrayBuffer afterward.
There is no growing VAO cache and no DSA requirement.

Depth and color write masking are cached separately: `Clear` enables all writes and
a subsequent draw restores its pipeline's policies even when the pipeline is unchanged.
Buffer uploads use a cached CopyWriteBuffer binding, leaving vertex input untouched.
Texture uploads temporarily bind their texture and restore the previous binding
and unpack alignment in `finally`; these temporary changes do not alter the draw
binding cache. Each draw uses the program cache and applies its resolved sampler mapping.
Deletion invalidates buffer identities, removes texture
bindings, or unbinds the current program before deletion, so reused native handles
cannot produce stale cache hits. Passes still start with empty texture bindings.

Attribute, texture-unit and texture-size limits are queried once per device.
Scissor testing is disabled at device initialization and has no public mutation API.
Resource creation checks native GL errors before publishing handles; failure deletes
the allocation. These checks are not added before each draw. GLFW context/swap errors
are surfaced as exceptions; a native presentation attempt is terminal on failure.
Swap interval is set on first presentation and only when its requested value
changes thereafter, independently for each context: VSync uses 1, Immediate 0.

## Migration from the original API

| Original usage | Current usage |
| --- | --- |
| Static `GLGraphicsDevice.ConfigureWindow/CreateGLDevice` | One `OpenGLBackend(options)` shared by window setup and device creation |
| `MBG.Platform.Windows` | `MBG.Platform.Windowing` |
| Persistent presentation target and manual `Resize` | `CreateSurface` → `TryAcquireFrame` → `frame.ColorTarget` |
| Device/command presentation coupling | `device.Submit(commands)` followed separately by `frame.Present(mode)` |
| `GraphicsPipelineDescriptor` builder | `GraphicsPipelineBuilder`; `ToDescription()` produces an immutable snapshot |
| Mutable shader texture-name/slot configuration | `WithBindingLayout(new PipelineLayout(new TextureBinding(name, slot)))` before Build |
| Texture filtering/addressing creation arguments | `CreateSampler(SamplerDescription)` and `SetSampler(slot, sampler)` |
| Initial arrays required for buffers | `CreateBuffer<T>(usage, elementCount, updateHint)` plus immediate or recorded updates |
| Abandoned recordings without cleanup | `using` for encoder, command buffer and frame; Dispose cancels unsubmitted work |

Keep public resources alive until their last **new** binding/update/creation use.
Existing recorded work and pipeline shader dependencies survive public disposal.
Bind every required texture slot per pass; an explicit sampler remains optional.
Use the [README loop](../../README.md#rendering-usage) or the complete
[demo](../../examples/MBG.Demo/Program.cs), which includes offscreen rendering and ordered uploads.

## Verification

`dotnet test modules/graphics/tests/MBG.Graphics.Tests/MBG.Graphics.Tests.csproj` runs frontend
contract tests with a fake backend and no window/native dependencies. They cover
ownership, ordered deferred execution, captured bindings, pass validation,
disposed resources, and single-use submissions including execution failures.

`dotnet test modules/graphics/tests/MBG.Graphics.Backend.OpenGL.Tests` validates options and actual-context
acceptance (including rejection of version fallback), resolved layout validation,
shared-program A/B/A mapping and render-state cache transitions without native initialization.
These are backend logic tests with injected uniform/state sinks, not driver rendering
tests. Run `dotnet run --project examples/MBG.Demo` for interactive native rendering.
The demo has no smoke command-line option. Temporary native verification programs
are kept outside the production projects and removed after use; see the
[integration results](graphics-integration.md) for what was actually tested.
Frontend tests additionally cover snapshot isolation, repeated Build, state presets,
capability rejection and dependency cleanup after pipeline creation failure.

## Lifetime verification

Fake-backend tests count physical destruction and reject use-after-free during draws.
They cover public disposal before submission, dependency sharing, unique retention,
Finish transfer, cancellation, repeated Dispose/Submit, partial execution errors,
delayed native retirement and shutdown with forgotten work and cleanup failures.
Additional regressions cover mixed pipelines/buffers/textures and clear order, 10000-command
cancellation, pool reuse while old buffers/retirements remain alive, combined execution
and retirement errors, range failures followed by valid draws, and allocation volume
for warmed streams containing clear/viewport/texture/draw commands.

Source: [frontend](../../modules/graphics/src/MBG.Graphics),
[OpenGL implementation](../../modules/graphics/src/MBG.Graphics.Backend.OpenGL),
[rendering example](../../examples/MBG.Demo/Program.cs).
