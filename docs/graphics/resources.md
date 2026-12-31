# Resources and pipelines

[Rendering](README.md) | [Commands](commands.md) | [Lifetimes](lifetimes.md)

Create resources through a `GraphicsDevice`. The recipes below assume `device`
from the [complete setup](README.md#complete-example). Resources cannot be mixed
across devices. Dispose public wrappers after their final new use; recorded work
retains its own dependencies.

## Buffers

Namespace: `MBG.Graphics.Resources.Buffers`.

```csharp
using var indices = device.CreateBuffer<ushort>(BufferUsage.Index,
    new ushort[] { 0, 1, 2 });
using var values = device.CreateBuffer<float>(BufferUsage.Vertex,
    elementCount: 1024, BufferUpdateHint.Dynamic);
values.Update(new float[] { 1, 2, 3 }, elementOffset: 4);
```

| Setting / member | Contract |
| --- | --- |
| `BufferUsage.Vertex` / `Index` | Binding role; no uniform/storage roles |
| `BufferUpdateHint.Static` | Default allocation/update intent |
| `Dynamic` / `Streaming` | Frequent update hints; no resizing or performance guarantee |
| `ElementCount` | Fixed element capacity |
| `Update(data, elementOffset)` | Immediate bounded replacement, offsets in elements |
| `CreateBuffer<T>(usage, data, updateHint)` | Allocate and initialize from unmanaged values |
| `CreateBuffer<T>(usage, elementCount, updateHint)` | Allocate undefined contents |

Capacity in bytes is checked `elementCount * sizeof(T)` and must fit an `int`.
Zero capacity is allowed; only an empty update at offset zero fits. Negative counts,
offsets and out-of-range updates are rejected. Only `ushort` and `uint` buffers
can be bound as indices. `DrawIndexed(count, offset)` also uses element units.

Use [recorded uploads](commands.md#immediate-versus-ordered-updates) when an update
must occur between draws. Binding a buffer does not snapshot its contents.

## Vertex layouts

Namespace: `MBG.Graphics.Resources.Vertices`. Define unmanaged sequential fields
and calculate offsets from their actual layout:

```csharp
using MBG.Graphics.Resources.Vertices;
using System.Numerics;
using System.Runtime.InteropServices;

[StructLayout(LayoutKind.Sequential)]
public struct Vertex
{
    public Vector2 Position;
    public Vector2 UV;

    public static readonly VertexLayout Layout = VertexLayout.For<Vertex>(0,
        new(0, (int)Marshal.OffsetOf<Vertex>(nameof(Position)), VertexFormat.F32x2),
        new(1, (int)Marshal.OffsetOf<Vertex>(nameof(UV)), VertexFormat.F32x2));
}
```

The first `For<T>` argument is the instance divisor; use zero for supported
per-vertex drawing. The stride comes from `Unsafe.SizeOf<T>()`. Locations must be
unique, and attributes must fit inside the stride. Layouts copy their input arrays.
Match shader locations and types to the layout. Integer formats use integer shader
inputs; normalized integer formats feed floating-point inputs. OpenGL rejects F64
attributes and validates locations against the device limit.

## Textures

Namespace: `MBG.Graphics.Resources.Textures`.

```csharp
using var texture = device.CreateTexture2D(1, 1, TextureFormat.RGBA8,
    new byte[] { 255, 255, 255, 255 });
texture.Update(new byte[] { 255, 0, 0, 255 });
```

`Texture2DDescription(width, height, format)` describes a single-level 2D image.
Color formats are unsigned normalized `R8`, `RG8`, `RGB8`, `RGBA8`; `Depth32Float`
stores 32-bit floating-point depth. Creation bytes must exactly match the format
and dimensions. Empty creation data allocates uninitialized contents.

Rows are tightly packed with no padding, flipping or color conversion. OpenGL
treats the first supplied row as the bottom row. Rectangle updates use
`Update(data, x, y, width, height)` and tightly packed replacement rows.
`Update(data)` replaces the whole image immediately.

Set `Usage = TextureUsage.RenderTarget | TextureUsage.Sampled` for an offscreen
color image to render into and sample in a later pass. Depth attachments require
`Depth32Float` and render-target usage. See [offscreen passes](commands.md#offscreen-passes).

## Samplers

```csharp
using var sampler = device.CreateSampler(new SamplerDescription
{
    Filter = TextureFilter.Nearest,
});
```

Sampling settings are immutable and separate from the texture. Filtering supports
Nearest/Linear for minification and magnification; addressing supports Repeat,
ClampToEdge and MirroredRepeat for both axes. Defaults are Linear/Repeat.

Bind with `encoder.SetSampler(slot, sampler)` inside a pass. An unset sampler or
`SetSampler(slot, null)` uses Linear/Repeat. One texture can use different samplers
in different draws/slots. Each pass resets bindings.

## Shader code and pipeline creation

Namespaces: `MBG.Graphics.Resources.Shaders`, `MBG.Graphics.Pipelines`.
`ShaderCode.FromSource(format, source)` copies code and identifies its format and
entry point. OpenGL accepts GLSL with entry point `main`; shader `#version` text
is sent unchanged to the driver. HLSL, SPIR-V and DXIL are format contracts, not
implemented translators.

Given vertex/fragment `ShaderCode` values and the `Vertex` type above:

```csharp
using var pipeline = device.CreateGraphicsPipeline()
    .WithShaders(vertexShader, fragmentShader)
    .WithLayout(Vertex.Layout)
    .WithBindingLayout(new PipelineLayout(new TextureBinding("image", 0)))
    .WithBlendState(BlendState.AlphaBlend)
    .WithDepthState(DepthState.Disabled)
    .Build();
```

The fragment shader must actively use `uniform sampler2D image;`. Set the texture
with `encoder.SetTexture(0, texture)` before drawing.

`GraphicsPipelineBuilder` is mutable; `ToDescription()` produces an immutable
snapshot accepted by `device.CreateGraphicsPipeline(description)`. Later builder
changes do not alter descriptions or pipelines. Every `Build()` creates a new
pipeline; there is no implicit program cache.

| Default state | Behavior |
| --- | --- |
| Opaque | Blending disabled |
| Depth disabled | Neither depth testing nor writing |
| Cull none, counter-clockwise front face | No face culling |
| Triangles | Indexed triangle topology |
| Empty binding layout | Valid for shaders without active texture inputs |

`BlendState.AlphaBlend` uses straight alpha: source alpha / one minus source alpha
for RGB, one / one minus source alpha for alpha. Custom blend states support
separate factors/operations and a color-write mask. Depth presets use less-than;
ReadOnly disables depth writes. Custom writes require testing (use Always for
unconditional writes). Rasterizer state selects culling and winding.

## Texture input mapping

`PipelineLayout` maps shader input names to texture/sampler slots. Names are ordinal
and case-sensitive. Duplicate names or slots are rejected; slot aliasing is not
supported. Every active scalar `sampler2D` must be declared. Missing, misspelled
or optimized-out declarations fail pipeline creation; arrays and other sampler
types are unsupported. Each required texture slot must be bound for every draw.

Runtime texture and sampler bindings remain separate. The mapping is immutable
pipeline state, not mutable shader configuration.

## Share a shader program

Given the shader values and layout above:

```csharp
using var program = device.CreateShaderProgram(vertexShader, fragmentShader);
var builder = device.CreateGraphicsPipeline()
    .WithShader(program)
    .WithLayout(Vertex.Layout)
    .WithBindingLayout(new PipelineLayout(new TextureBinding("image", 0)));
using var opaque = builder.Build();
using var transparent = builder.WithBlendState(BlendState.AlphaBlend).Build();
program.Dispose(); // The pipelines retain their shader dependency.
```

Source-based builds create independent programs. `WithShader` explicitly shares
a program without taking ownership of its public wrapper. A reusable description
only borrows that wrapper: it must still be alive when creating another pipeline
from the description. Existing pipelines retain their own dependency.

Source: [resources](../../modules/graphics/src/MBG.Graphics/Resources),
[pipelines](../../modules/graphics/src/MBG.Graphics/Pipelines).
