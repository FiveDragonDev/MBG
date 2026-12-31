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
Each draw captures its bindings. The complete submission is checked for disposed
resources before backend execution. Command buffers are single-use, including after
an execution failure; backend execution is not transactional.
Call `target.Present()` after successful submission and before the next submission.
The backend manages surface resizing at frame acquisition, swapchain recreation,
native command buffers and submission fences as required by its API.

Dispose resources/device before the presentation window. Backend resource disposal
must defer destruction or wait while native work still references a resource.
Device disposal must drain outstanding work, including an unfinished frame.
The frontend disposes remaining pipelines before other resources and the backend last.
Keep resources alive until submission; recording does not copy buffer contents.
Pipelines built with `WithVertexShader`/`WithFragmentShader` own their shader program;
programs passed via `WithShader` remain caller-owned. Calls are single-threaded.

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
pipeline.Shader.SetTextureSlot("image", 0);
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
current bindings. `Finish()` copies commands and references into a command buffer
and prevents further recording. Buffer contents remain live until submission.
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
uses hidden windows and two contexts to check context activation, recording,
uploads, repeated draws, Clear/depth mask, pixel output, presentation and disposal.
It is built by the solution but is not executed by `dotnet test`.
`dotnet run --project examples/MBG.Demo/MBG.Demo.csproj -- --smoke` runs the normal
demo workflow for three frames and exits, for a bounded desktop smoke check.

## Next lifetime stage (not implemented)

Ownership remains unchanged. A future lifetime redesign needs explicit internal
recorded/submitted resource retention, submission completion tracking (fences or
serials), deferred destruction, and a defined shutdown/drain policy. Resource
identity/generation must remain distinct from reusable native handles. Decisions
about disposing resources after recording, failed submissions and pipeline-owned
shaders must be made together; no public AddRef/Release is introduced here.

Source: [frontend](../../src/MBG.Graphics),
[OpenGL implementation](../../src/MBG.Graphics.Backend.OpenGL),
[rendering example](../../examples/MBG.Demo/Program.cs).
