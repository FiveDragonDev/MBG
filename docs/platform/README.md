# Windows and events

[Documentation](../README.md) | [Rendering](../graphics/README.md)

`MBG.Platform.Windowing` defines `IWindowSystem`, `IWindow`, `WindowCreateInfo` and
`WindowEvent`. `MBG.Platform.Windowing.GLFWBackend` implements them using GLFW.

## Creation and lifetime

```csharp
using MBG.Platform.Windowing;
using MBG.Platform.Windowing.GLFWBackend;

using IWindowSystem windows = new GLFWWindowSystem();
using IWindow window = windows.CreateWindow(new WindowCreateInfo
{
    Title = "Window",
    Width = 800,
    Height = 600,
});

while (window.IsOpen)
{
    windows.WaitEvents();
    foreach (var e in window.PollEvents())
        Console.WriteLine(e.Type);
}
```

This creates a window without a graphics context. For OpenGL, construct an
`OpenGLBackend(options)`, use its `CreateWindowSystem()`, create the window,
then call `graphics.CreateDevice(window)` with the same backend instance.

All active GLFW window systems must be created on the same thread. Window access,
event pumping and graphics operations run on that thread; use the main thread on
platforms that require it. The first system initializes GLFW, and disposing the
last system terminates it. A system disposes its remaining windows on disposal;
individually disposed windows are removed from its registry immediately.
Dispose graphics resources and devices before their windows.

| Creation property | Default / behavior |
| --- | --- |
| `Title` | Required, non-null string |
| `Width`, `Height` | Required, positive integers |
| `Resizable`, `Visible` | Both `true` |
| `Mode` | `Windowed`; also `Borderless` and `Fullscreen` |
| `State` | `Normal`; also `Minimized` and `Maximized` |

Fullscreen uses the primary monitor's current video-mode dimensions. Borderless
disables decorations and uses the primary monitor's work-area dimensions when
available; it does not explicitly position the window at the work-area origin.
The supplied width and height must still be positive in these modes.

`Title` and `State` can be changed after creation. `Show()`/`Hide()` control
visibility. `Close()` sets GLFW's close flag; it does not destroy the window.
`IsOpen` reads that flag. Use `Dispose()` to release the native window.

## Event pumping and payloads

Use `ProcessEvents` for a continuously updating loop and `WaitEvents` for an idle
window. A typical per-window handler, after pumping through the window system:

```csharp
foreach (var e in window.PollEvents())
{
    switch (e.Type)
    {
        case WindowEventType.FramebufferResized:
            Console.WriteLine($"Framebuffer: {e.Vec2}");
            break;
        case WindowEventType.CloseRequested:
            window.Close();
            break;
    }
}
```

`ProcessEvents()` polls native events without waiting. `WaitEvents()` blocks until
native events are available. Both pump GLFW globally; `window.PollEvents()` only
drains that window's managed event queue and does not pump GLFW itself.

| `WindowEventType` | `Vec2` payload |
| --- | --- |
| `Moved` | Window X/Y position |
| `WindowResized` | Window width/height |
| `FramebufferResized` | Framebuffer width/height in pixels |
| `CloseRequested` | None |
| `FocusGained`, `FocusLost` | None |

Reading `Vec2` for an event without a payload throws `InvalidOperationException`.
The two signed 32-bit values are packed into a private `ulong`; event construction
uses the corresponding static factories on `WindowEvent`.

Callbacks append events to a staging list. `PollEvents()` swaps staging and active
lists and returns a `ReadOnlySpan<WindowEvent>` over the active list. Consume the
span immediately, before the next poll or disposal. Copy events if they must be
retained. Programmatic `Close()` sets the flag directly and does not enqueue a
`CloseRequested` event through the managed queue.

## Framebuffer sizing

`Width`/`Height` are window dimensions; `FramebufferSize` returns both pixel
dimensions with one native query and can differ under display scaling. The OpenGL
surface queries this property and `FramebufferGeneration` during acquisition and
submission/presentation validation. `TryAcquireFrame` returns false for zero-size
or minimized drawables; the demo then waits for events. Targets are frame-scoped:
there is no `PresentationTarget.Resize`. A resize invalidates acquired work, even
when dimensions subsequently return to their old values. Cancel and re-record.

`GLFWWindow.Handle` is borrowed. Access validates the creating thread and
window lifetime; retaining the native pointer does not extend that lifetime.
Native window hints are reset for each creation, then the optional configuration
callback runs, followed by the mode/visibility/resizability hints. Hints are also
reset in `finally`, including failed callbacks/creation. GLFW initialization and
creation errors include the native error code and description.

Source: [window contracts and GLFW implementation](../../modules/platform/src/MBG.Platform/Windowing).
