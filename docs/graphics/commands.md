# Passes, commands and presentation

[Rendering](README.md) | [Resources](resources.md) | [Lifetimes](lifetimes.md)

`CommandEncoder` records ordered operations without native rendering calls.
`Finish()` produces a single-use `CommandBuffer`; `device.Submit(commands)` executes
it. Presentation is a separate `frame.Present(mode)` operation.

## Recording sequence

```text
CreateCommandEncoder
  Optional uploads
  BeginRenderPass
    Bind pipeline, vertex/index buffers, textures and samplers
    Optional viewport / clear / uploads / indexed draws
  EndRenderPass
  Optional further passes or uploads
Finish
Submit
```

Passes are sequential, never nested. Empty buffers and upload-only buffers are
valid. `Finish` requires no open pass and makes the encoder terminal. Use `using`
for encoders and buffers so abandoned work is cancelled.

| Encoder API | Where allowed / effect |
| --- | --- |
| `BeginRenderPass(description)` | Outside a pass; select attachments and load/store operations |
| `SetPipeline(pipeline)` | Inside a pass; depth testing requires pass depth |
| `SetVertexBuffer(0, buffer)` | Inside a pass; only slot 0 is supported |
| `SetIndexBuffer(buffer)` | Inside a pass; `ushort` or `uint` elements |
| `SetTexture(slot, texture)` | Inside a pass; null unbinds, current attachments cannot be sampled |
| `SetSampler(slot, sampler)` | Inside a pass; null selects default sampling |
| `SetViewport(x,y,width,height)` | Inside a pass; dimensions must be nonnegative |
| `Clear(r,g,b,a)` | Inside a pass; clear all color channels and declared depth to 1 |
| `DrawIndexed(count, offset = 0)` | Inside a pass; range in index elements |
| `UpdateBuffer` / `UpdateTexture` | Before, inside or after a pass |
| `EndRenderPass()` | Close the current pass |

Each pass resets bindings and sets the viewport to attachment dimensions. Rebind
pipeline, buffers and required textures. Bindings persist across draws within a
pass. Draw validation checks the index-buffer range, stride, required texture
slots and zero instance divisor; it does not inspect individual index values.

## Presentation frames

`TryAcquireFrame(out frame)` captures drawable dimensions, depth availability and
generation. False means no drawable area. Only one frame can be active per surface.
Its `ColorTarget` is valid only for that acquisition.

You may submit several buffers before presenting, including offscreen/upload-only
buffers. Presenting without any submission is allowed, but contents are unspecified.
`Present` defaults to VSync; Immediate requests no swap-interval wait. A native
presentation attempt is terminal even when it fails. Presentation does not wait
for GPU completion.

Submission preflights every presentation pass before issuing commands. A changed
size or generation rejects stale work, including resize-away-and-back. Present
also checks the drawable. Dispose the old buffer/frame, acquire and re-record;
there is no manual `PresentationTarget.Resize`. Pump events before acquisition.

## Attachment operations

`RenderPassDescription` accepts either a presentation target or a color texture.

| Property | Meaning |
| --- | --- |
| `ColorLoad` / `DepthLoad` | Load preserves, Clear uses clear values, DontCare makes no preservation promise |
| `ClearColor` / `ClearDepth` | Values for load clears; depth must be finite and in [0,1] |
| `ColorStore` / `DepthStore` | Store preserves results; DontCare permits discard |
| `DepthTexture` | Offscreen Depth32Float attachment with matching dimensions and render-target usage |
| `UseSurfaceDepth` | Use depth supplied by the presentation drawable |

Do not combine a drawable color target with texture depth. Texture attachments have
one level and one sample; there are no resolve operations. OpenGL 3.3 currently
retains contents for Store DontCare. Clears ignore pipeline write masks; later
draws restore their pipeline policies.

## Offscreen passes

This recipe assumes a configured `device`, an acquired `frame`, and a pipeline
declaring `image` at slot 0 with compatible `vertices` and `indices`. Imports:
`MBG.Graphics.Rendering` and `MBG.Graphics.Resources.Textures`.

```csharp
using var offscreen = device.CreateTexture2D(new Texture2DDescription(256, 256, TextureFormat.RGBA8)
{
    Usage = TextureUsage.RenderTarget | TextureUsage.Sampled,
});
using var encoder = device.CreateCommandEncoder();
encoder.BeginRenderPass(new RenderPassDescription(offscreen)
{
    ColorLoad = AttachmentLoadOperation.Clear,
    ClearColor = new(0.1f, 0.2f, 0.4f, 1),
});
encoder.EndRenderPass();

encoder.BeginRenderPass(new RenderPassDescription(frame.ColorTarget)
{
    ColorLoad = AttachmentLoadOperation.Clear,
});
encoder.SetPipeline(pipeline);
encoder.SetTexture(0, offscreen);
encoder.SetVertexBuffer(0, vertices);
encoder.SetIndexBuffer(indices);
encoder.DrawIndexed(indices.ElementCount);
encoder.EndRenderPass();
using var commands = encoder.Finish();
device.Submit(commands);
frame.Present();
```

For repeated frames, create the offscreen texture outside the loop. Sampling a
current attachment is rejected. A later pass may sample the previous result
without an explicit barrier in the OpenGL backend. Offscreen-only submission does
not need a surface or acquired frame, though OpenGL still needs its device context.

## Immediate versus ordered updates

| API | Source bytes consumed | Execution |
| --- | --- | --- |
| `buffer.Update` / `texture.Update` | During the call | Immediately |
| `encoder.UpdateBuffer` / `UpdateTexture` | Copied when recorded | At that position in the submitted stream |

Recording a binding retains storage, not a content version. An immediate update
after recording can change what an earlier recorded draw sees. Use ordered uploads
for explicit versions between draws. Within a pass with resources already bound:

```csharp
encoder.UpdateBuffer(vertices, firstVertices);
encoder.DrawIndexed(indices.ElementCount);
encoder.UpdateBuffer(vertices, secondVertices);
encoder.DrawIndexed(indices.ElementCount);
```

The two arrays/spans must contain the buffer's unmanaged vertex type. They may be
changed or released after recording because the encoder owns copies. Staging arrays
are returned on cancellation or after synchronous submission dispatch, including
partial failure. Updates never resize resources.

## Failure handling

Recording validation failures leave the encoder available for correction or
disposal; an invalid `Finish` does not seal it. Submission preflight failures issue
no work and do not consume the buffer. Once execution begins, success and failure
are both terminal; already issued commands are not rolled back. See
[ownership and failure states](lifetimes.md) for cleanup and native retirement.

Source: [commands](../../modules/graphics/src/MBG.Graphics/Commands),
[presentation](../../modules/graphics/src/MBG.Graphics/Rendering).
