# OpenGL configuration and supported features

[Rendering](README.md) | [Windowing](../platform/README.md) | [Backend internals](../architecture/graphics.md)

`MBG.Graphics.Backend.OpenGL.OpenGLBackend` holds immutable, per-instance context
options. Use the same instance to create the window system, device and surface.

## Configure a context

```csharp
using MBG.Graphics.Backend.OpenGL;
using MBG.Platform.Windowing;

OpenGLBackend graphics = new(new OpenGLOptions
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
    Title = "OpenGL", Width = 800, Height = 600,
});
using var device = graphics.CreateDevice(window);
using var surface = graphics.CreateSurface(device, window);
Console.WriteLine(device.Information);
```

Options are validated before native initialization. GLFW receives one context
request; there is no fallback retry. Actual version must meet or exceed the
requested desktop GL major/minor version (minimum 3.3). Profile, debug flag and
forward-compatible flag must match exactly. Compatibility profile requires
`ForwardCompatible = false`.

| Option | Requirement |
| --- | --- |
| `DepthBits`, `StencilBits` | Minimum attachment bits; zero means no requirement |
| `Samples` | Zero disables requested MSAA; otherwise a minimum of at least two |
| `SrgbCapable` | True requires sRGB drawable encoding and enables framebuffer conversion; false disables conversion |
| `DebugContext` | Request debug context; supported debug output goes to `System.Diagnostics.Trace` |

Framebuffer hints are preferences to GLFW, so device creation checks actual
attachment sizes, sample count and encoding. Rejection reports requested and
actual values. Failed device creation restores the previous current context and
leaves the window caller-owned.

Platform's default windows use no client API. For advanced composition, pass this
backend instance's `ConfigureWindow` callback to `GLFWWindowSystem`; a plain default
Platform window does not supply the GL context this adapter needs.

## Device information

`device.Information` exposes immutable driver/implementation data: GL/GLSL strings,
vendor, renderer, maximum texture size, combined texture slots and vertex attribute
count. Cast to `OpenGLDeviceInformation` for numeric version, profile, context
flags, framebuffer properties and debug-output support. Other backends may return
null for the optional information contract.

Combined texture slots are not per-shader-stage guarantees. GLSL compilation/linking
also enforces driver stage limits. `ImplementedFeatures` describes implemented
operations, not every feature supported by the native context.

## Implemented scope

- Indexed Triangles, TriangleStrip, Lines, LineStrip and Points.
- One vertex buffer slot (0), per-vertex inputs; no F64 vertex attributes.
- Single-level 2D color/depth textures and independent samplers.
- Blending, color write masks, depth testing/writes, culling and winding.
- Ordered buffer/texture updates, sequential presentation/offscreen passes.
- One color attachment and optional depth; no texture multisample/resolve API.
- One surface per device on its original window, one live device per context.

Newer contexts do not enable compute, instancing, additional queues, render graphs,
context sharing or raw-GL interop. Stencil bits may be requested, but stencil
pipeline operations are not exposed. There is no general context-loss recovery.

## Thread and native-state ownership

Each backend exclusively manages its context state. Creating another live device
for the same context is rejected. Independent devices may switch contexts on the
owning thread without invalidating each other's caches. External mutation of the
owned GL state is unsupported; the borrowed GLFW handle is not an interop contract.

Recording validates access without making a context current. Resource creation,
updates, pipeline input resolution, submission, deletion and presentation activate
the required context. `WaitIdle` uses `glFinish` at shutdown.

Debug output is synchronous when a debug context supports GL 4.3 or KHR_debug;
the callback remains rooted until disposal. Debug output is optional. Native
allocation/setup errors are checked before publishing resources, rather than
after every draw. Window/context/swap errors surface as exceptions.

## Update and presentation behavior

Buffers use StaticDraw/DynamicDraw/StreamDraw hints. Partial writes and ordinary
full writes use synchronized `BufferSubData`; a nonempty full Streaming rewrite
orphans storage before upload, preserving handle and capacity. Empty writes do
nothing. Hints do not guarantee stall-free uploads.

Textures use `TexSubImage2D` with unpack alignment 1 and restored temporary bindings.
This supports tightly packed odd-width RGB rows. Storage has maximum level zero.
Offscreen passes create/check a transient framebuffer and delete it at pass end
or abort. No framebuffer cache retains attachments.

VSync sets swap interval 1; Immediate sets 0. The backend changes the interval on
first presentation and when the requested mode changes, independently per context.

Source: [OpenGL adapter](../../modules/graphics/src/MBG.Graphics.Backend.OpenGL).
