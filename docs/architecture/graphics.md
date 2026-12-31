# Graphics backend contracts

[Documentation index](../README.md) | [Windows and events](../platform/README.md)

`MBG.Graphics` references neither Platform nor any native graphics package. Its
public API describes resources and ordered rendering operations. A backend is
injected using `new GraphicsDevice(IGraphicsDeviceBackend)` and owned by that device.
Implementations in external assemblies need no `InternalsVisibleTo` access.

## Responsibilities

- `GraphicsDevice`: resource creation, ownership and command-buffer submission.
- `GraphicsPipelineDescriptor`: fluent shader/layout/blend/depth configuration and build.
- `CommandEncoder`: pass sequencing, bindings, draw validation and deferred recording.
- `CommandBuffer`: immutable, single-use recorded operations and resource references.
- `PresentationTarget`: framebuffer dimensions and presentation sequencing.
- `IGraphicsDeviceBackend`: access validation, shader-format support, resource
  creation, command executor and native presentation.
- `IRenderCommandBackend`: ordered execution of submitted pass/clear/viewport/draw operations.
- `IBufferBackend`: storage, size/usage metadata and bounded typed updates.
- `ITexture2DBackend`: single-level texture storage and rectangular byte updates.
- `IShaderProgramBackend`: backend-owned vertex/fragment program resource. There is
  no public `Use` operation; shaders are selected through a pipeline.
- `IGraphicsPipelineBackend`: backend-owned compiled pipeline or equivalent state.
   Pipeline creation receives layout, backend shader objects and blend/depth states.

The frontend validates ownership, disposal, draw ranges and frame sequencing.
The backend validates native capabilities and implements synchronization. Commands
may execute immediately or be recorded for submission. `ValidateAccess` checks the
owning thread/device state and must not activate a native context or change native
state. Recording and resource validation therefore require no native calls.
Backends activate their context at actual execution boundaries: resource creation,
updates, shader configuration, deletion, submission (`BeginFrame`), presentation
and device shutdown. A submitted pass executes synchronously through `EndFrame`,
without application callbacks or context switches between its commands.

## Frame and lifetime

Call `device.PresentationTarget.Resize(width, height)` with positive framebuffer
dimensions; skip rendering while minimized. Create a command encoder and call
`BeginRenderPass(target)` to capture dimensions and establish a full-target viewport.
Record clear/viewport commands, `SetPipeline`, `SetVertexBuffer(0, buffer)`,
`SetIndexBuffer(buffer)` and `DrawIndexed(count, offset)`, then `EndRenderPass()`.
`Finish()` seals the encoder. No rendering executes until `device.Submit(commands)`.
Each draw captures its bindings. Recording retains internal resource lifetimes;
public disposal after recording does not invalidate submission. Command buffers are single-use, including after
an execution failure; backend execution is not transactional.
Call `target.Present()` after successful submission and before the next submission.
The backend manages surface resizing at frame acquisition, swapchain recreation,
native command buffers and submission fences as required by its API.

Dispose resources/device before the presentation window. Calls are single-threaded.
Use `using` for both encoders and command buffers, including when submission might
be skipped. Recording retains storage, not a copy of buffer contents or pixels.

### Public disposal and dependencies

Each public wrapper owns one internal lifetime reference. `Dispose` releases that
owner and permanently rejects new bindings, updates and shader configuration through
that wrapper. Existing bindings/commands remain valid. Read-only metadata remains
readable. There are no public reference-count operations and no finalizers making
native calls.

A pipeline always retains its shader lifetime, independently of the shader wrapper.
`WithShader` borrows the caller's public program without taking its public ownership.
Disposing either of two pipelines sharing a program cannot break the other.
For source-built pipelines the temporary program wrapper releases its owner after
pipeline creation (or failure). The same dependency rule applies in both cases.
`GraphicsPipeline.Shader` is removed; use `pipeline.SetTextureSlot(name, slot)` to
configure the retained program, or create an explicit program for sharing with
`WithShader`. Sampler configuration is shared program state, not per-pipeline state.

### Recorded work and cancellation

An encoder retains each unique resource once when bound, even across repeated draws.
`Finish` transfers these references to the command buffer and clears encoder data.
Disposing an unfinished encoder cancels recording. Disposing an unsubmitted command
buffer cancels its commands. Both operations are idempotent and clear CPU references.
Successful submission and partial execution failure are terminal: neither can be
replayed. CPU delegates are cleared even on failure; resources transfer to native
retirement. An execution error is rethrown, or aggregated with a retirement error.
Execution is not transactional; a subsequent submission begins a fresh pass.

Recording validation errors leave the encoder usable (or explicitly disposable).
Invalid `Finish` does not seal it. Submission preflight errors (foreign device,
device unavailable, pending presentation) issue no work and do not consume the
command buffer; fix the precondition and retry, or dispose it. Shutdown cancels it.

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
Depth states use a less-than comparison; ReadOnly disables depth writes, Disabled
disables both testing and writes. `Clear` clears color and depth (to 1).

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
using MBG.Platform.Windows;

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
var (width, height) = window.GetFramebufferSize();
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
MBG's indexed triangles, single-level 2D textures, alpha blending and depth testing.
Compute, instancing, offscreen targets and double vertex inputs are not enabled by
a newer context. Cast to `OpenGLDeviceInformation` for numeric context version,
profile, context flags, framebuffer properties and driver debug-output support.
Shader source, including `#version`, is passed unchanged to the driver.

With `DebugContext = true`, GL 4.3 or `GL_KHR_debug` enables synchronous debug
output to `System.Diagnostics.Trace`. The delegate stays rooted until unregistered
at device disposal (or failed initialization). Debug extensions are not required
for ordinary rendering; a debug context without KHR/core output remains usable.

The old static `GLGraphicsDevice.ConfigureWindow/CreateGLDevice` pair is obsolete
and retained only for source migration with default options. The primary API is
`OpenGLBackend`. Advanced composition can pass **that instance's** `ConfigureWindow`
to `GLFWWindowSystem` and later call its `CreateDevice`; no global options exist.

The present scope is one presentation target per device, one presentation pass per
encoder, vertex buffer slot 0, vertex/index buffers and indexed triangles.
Offscreen render targets, multiple queues, compute dispatch and instanced
drawing are not exposed.

## Textures

`CreateTexture2D(width, height, format, data, filter, addressMode)` creates a
single-level 2D texture. Formats are unsigned normalized `R8`, `RG8`, `RGB8` and
`RGBA8`. Data contains tightly packed rows with no padding, in channel order;
its size must exactly match the dimensions and format. Empty creation data
allocates uninitialized storage. No row flipping or color-space conversion occurs.
OpenGL treats the first supplied row as the bottom row.

Filtering (`Nearest` / `Linear`, default `Linear`) applies to both minification and
magnification. Addressing (`Repeat`, `ClampToEdge`, `MirroredRepeat`, default
`Repeat`) applies to both axes. These settings are fixed at creation.
`texture.Update(data)` replaces the whole image; `Update(data, x, y, width, height)`
replaces a bounded rectangle with tightly packed rows. Updates execute immediately;
recording retains the resource, not a copy of its pixels.

Configure a named shader texture input using `shader.SetTextureSlot("image", 0)`
before submission, then record `encoder.SetTexture(0, texture)` before drawing.
Bindings persist for subsequent draws in that pass; passing `null` unbinds a slot.
Each pass starts with empty texture bindings. Ownership and resource lifetime are
checked in the same way as buffers. Native size and slot limits are backend checks.

```csharp
using var texture = device.CreateTexture2D(1, 1, TextureFormat.RGBA8,
    new byte[] { 255, 255, 255, 255 }, TextureFilter.Nearest);
pipeline.SetTextureSlot("image", 0);
// Inside the render pass, with pipeline and buffers bound:
encoder.SetTexture(0, texture);
encoder.DrawIndexed(indexCount);
```

In GLSL 3.3 declare `uniform sampler2D image;` and sample it with
`texture(image, uv)`. The input must be active in the linked shader.
`SetTextureSlot` changes program state immediately, so its value is not captured
by command recording. Texture slots used by a draw must be bound by the caller.

## Buffer and draw ranges

`CreateBuffer<T>(usage, data)` copies unmanaged elements into backend storage.
Bind a vertex buffer with `SetVertexBuffer(0, buffer)` and an index buffer with
`SetIndexBuffer(buffer)`. Index elements must be `ushort` or `uint`.
`DrawIndexed(indexCount, indexOffset)` measures both arguments in index elements,
not bytes. Both must be non-negative and the selected range must fit the index
buffer. The OpenGL backend converts the offset to bytes and draws triangles.
`buffer.Update(data, elementOffset)` replaces an existing element range without
resizing; an update outside `ElementCount` is rejected. Offsets are in elements.

The vertex element size must equal the pipeline layout's stride. Draw validation
does not scan index values to verify that each referenced vertex exists; supply
indices within the vertex buffer's element range.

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

The encoder stores ordered backend callbacks and a set of referenced resources.
`SetPipeline` and buffer bindings update encoder state; each draw records the
current bindings. `Finish()` transfers retention to a command buffer, clears encoder
storage and prevents further recording. Buffer contents remain live until submission.
Target dimensions are captured at `BeginRenderPass`, so resize before recording.

### OpenGL context and state ownership

Each OpenGL backend exclusively manages the GL state of its window context; use
one device per context. Switching to another device/context does not invalidate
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

Depth write masking is cached separately: `Clear` enables writes and a subsequent
draw restores its pipeline's write policy even when the pipeline is unchanged.
Buffer uploads use a cached CopyWriteBuffer binding, leaving vertex input untouched.
Texture uploads temporarily bind their texture and restore the previous binding
and unpack alignment in `finally`; these temporary changes do not alter the draw
binding cache. Shader configuration uses the same program cache as draws and may
leave that program current. Deletion invalidates buffer identities, removes texture
bindings, or unbinds the current program before deletion, so reused native handles
cannot produce stale cache hits. Passes still start with empty texture bindings.

Attribute, texture-unit and texture-size limits are queried once per device.
Swap interval is set on first presentation and only when its requested value
changes thereafter, independently for each context: VSync uses 1, Immediate 0.

## Verification

`dotnet test tests/MBG.Graphics.Tests/MBG.Graphics.Tests.csproj` runs frontend
contract tests with a fake backend and no window/native dependencies. They cover
ownership, ordered deferred execution, captured bindings, pass validation,
disposed resources, and single-use submissions including execution failures.

`dotnet run --project tests/MBG.Graphics.OpenGL.Smoke/MBG.Graphics.OpenGL.Smoke.csproj`
is a separate opt-in native executable requiring a desktop with OpenGL 3.3. It
uses hidden windows to check context/version/profile validation, debug callback
lifetime, MSAA, hint isolation, failed creation, recording without context
activation, clear, presentation and disposal. Its debug/MSAA checks require GL 4.3
and 4x MSAA. The sRGB probe reports a rejected strict request as a driver limitation.
It is built by the solution but is not executed by `dotnet test`.
`dotnet run --project examples/MBG.Demo/MBG.Demo.csproj -- --smoke` runs the normal
demo workflow for three frames and exits, for a bounded desktop smoke check.

`dotnet test tests/MBG.Graphics.OpenGL.Tests` validates options and actual-context
acceptance (including rejection of version fallback) without native initialization.

## Lifetime verification

Fake-backend tests count physical destruction and reject use-after-free during draws.
They cover public disposal before submission, dependency sharing, unique retention,
Finish transfer, cancellation, repeated Dispose/Submit, partial execution errors,
delayed native retirement and shutdown with forgotten work and cleanup failures.

Source: [frontend](../../src/MBG.Graphics),
[OpenGL implementation](../../src/MBG.Graphics.Backend.OpenGL),
[rendering example](../../examples/MBG.Demo/Program.cs).
