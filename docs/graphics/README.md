# Rendering

[Documentation](../README.md) | [Windowing](../platform/README.md) | [OpenGL](opengl.md)

The rendering API separates device-owned resources, ordered command recording and
presentation. Select a backend at startup; use the common Graphics API for resource
creation and the frame loop.

## Objects and responsibilities

| Object | Role |
| --- | --- |
| `OpenGLBackend` | Configure compatible windows; create a device and surface |
| `GraphicsDevice` | Create resources/encoders and submit command buffers |
| `PresentationSurface` | Acquire one active drawable frame at a time |
| `PresentationFrame` | Expose a frame-scoped `ColorTarget`; present or cancel |
| `CommandEncoder` | Record passes, bindings, uploads and indexed draws |
| `CommandBuffer` | Hold finished, single-use recorded work |
| `GraphicsPipeline` | Immutable shader, vertex layout, input mapping and render states |

All resources belong to one device. Use window/graphics operations on the creating
thread (the main thread on platforms where GLFW requires it).

## Complete example

This program opens a window and clears it every frame. It needs no shader or vertex
data. References: `MBG.Graphics.Backend.OpenGL`, Graphics and Platform.

```csharp
using MBG.Graphics.Backend.OpenGL;
using MBG.Graphics.Devices;
using MBG.Graphics.Rendering;
using MBG.Platform.Windowing;

OpenGLBackend graphics = new(new OpenGLOptions
{
    RequestedVersion = new Version(3, 3),
    Profile = OpenGLProfile.Core,
});

using var windows = graphics.CreateWindowSystem();
using var window = windows.CreateWindow(new WindowCreateInfo
{
    Title = "Rendering",
    Width = 800,
    Height = 600,
});
using var device = graphics.CreateDevice(window);
using var surface = graphics.CreateSurface(device, window);

while (window.IsOpen)
{
    windows.ProcessEvents();
    _ = window.PollEvents();
    if (!window.IsOpen) break;

    if (!surface.TryAcquireFrame(out var acquired))
    {
        windows.WaitEvents();
        continue;
    }

    using var frame = acquired;
    using var encoder = device.CreateCommandEncoder();
    encoder.BeginRenderPass(new RenderPassDescription(frame.ColorTarget)
    {
        ColorLoad = AttachmentLoadOperation.Clear,
        ClearColor = new(0.1f, 0.2f, 0.4f, 1),
    });
    encoder.EndRenderPass();
    using var commands = encoder.Finish();
    device.Submit(commands);
    frame.Present(PresentMode.VSync);
}
```

`using` declarations dispose in reverse order: surface, device, window, window
system. A skipped/failed frame is cancelled by disposal. If acquisition returns
false, the drawable is zero-sized or minimized; wait for events before trying again.

## Add an indexed draw

Create long-lived resources before the loop. The
[complete demo](../../examples/MBG.Demo/Program.cs) contains vertex declarations,
GLSL sources, texture data and an animated ordered upload. Within an open pass,
after creating compatible `pipeline`, `texture`, `sampler`, `vertices` and `indices`:

```csharp
encoder.SetPipeline(pipeline);
encoder.SetTexture(0, texture);
encoder.SetSampler(0, sampler);
encoder.SetVertexBuffer(0, vertices);
encoder.SetIndexBuffer(indices);
encoder.DrawIndexed(indices.ElementCount);
```

The pipeline must declare the shader's texture input at slot 0. Index buffers use
`ushort` or `uint`; the vertex element size must match the layout stride.

## Read next

| Guide | Questions answered |
| --- | --- |
| [Resources and pipelines](resources.md) | How are layouts, shader inputs, textures and buffers created? |
| [Passes and commands](commands.md) | What can be recorded, when do uploads execute, how does offscreen rendering work? |
| [Lifetimes](lifetimes.md) | What survives disposal, when is submission terminal, how is work cancelled? |
| [OpenGL](opengl.md) | Which context options and rendering features are supported? |
| [Implementation and backend contracts](../architecture/graphics.md) | How do pooling, retention, dispatch and native state caches work? |

## Common errors

| Symptom | Check |
| --- | --- |
| Draw rejects a missing texture slot | Bind every input declared by `PipelineLayout` in each new pass |
| Pipeline creation rejects an input name | Match an active scalar GLSL `sampler2D`, including case; optimized-out inputs are rejected |
| Vertex stride mismatch | Use the same unmanaged vertex type for layout and buffer |
| Stale drawable/frame error | Cancel, acquire and re-record after resize; do not retain `ColorTarget` between frames |
| Depth-enabled pipeline rejected | Add a matching depth attachment or use available surface depth |
| New bind/update rejects a disposed resource | Keep its public wrapper alive through its final new use |
| Command buffer cannot be submitted again | Record a new one; submission is single-use once execution starts |

Pump events before acquisition rather than between acquisition and presentation.
Frame targets are not resizable persistent resources. Rendering does not scan index
contents, so ensure every index references an existing vertex.
