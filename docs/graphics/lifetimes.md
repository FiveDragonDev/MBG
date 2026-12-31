# Graphics ownership and lifetimes

[Rendering](README.md) | [Commands](commands.md) | [Backend contracts](../architecture/graphics.md)

Public resource ownership and native storage lifetime are distinct. Disposing a
public wrapper rejects new use, but existing recorded work and pipeline dependencies
keep the required backend resources alive.

## Ownership rules

- A device owns its backend and creates all resources used with that device.
- Each resource wrapper starts with one public ownership reference.
- A pipeline retains its shader independently of the shader wrapper.
- An encoder retains each unique resource once, even across repeated draws.
- `Finish` transfers these references to the command buffer without copying them.
- Submission transfers resource retention to backend retirement; cancellation
  releases it immediately.

Keep public wrappers alive through their final **new** binding, update or creation
use. Existing bindings remain usable after public disposal. Read-only metadata
remains readable. There are no public reference-count operations or finalizers
that issue native calls.

For example, after a texture has been recorded with `SetTexture`, disposing its
wrapper does not invalidate that recording. Calling `SetTexture` again with the
disposed wrapper is a new use and fails. Retention protects storage, not a copy
of its pixels or buffer values.

## Work objects

| Object / operation | Result |
| --- | --- |
| Dispose unfinished encoder | Cancel recording, return CPU storage, release resources |
| Finish encoder | Transfer storage to buffer; encoder becomes terminal |
| Dispose unsubmitted buffer | Cancel work and release retention |
| Submit preflight failure | No work issued; buffer remains unconsumed |
| Submit starts execution | Buffer becomes terminal, including on partial failure |
| Dispose active frame | Cancel acquisition; already issued work is not rolled back |
| Native Present attempt | End acquisition, including on failure |

Use `using` for frames, encoders and buffers even when submission is conditional.
A stale frame's work must be disposed and re-recorded for a new acquisition.
Repeated disposal is harmless. Submission and presentation are not replay APIs.

## Retirement

After execution (successful or partial), the backend owns an exactly-once release
callback. It invokes this when native work no longer needs frontend retention.
CPU command/staging arrays are already released independently of that callback.

OpenGL can release the callback immediately after CPU dispatch: GL preserves
storage needed by commands already issued before `glDelete*`. Deferred CPU work
still needs frontend references because GL has not seen those commands yet.
Other backends may retain the callback until asynchronous completion.

Last-reference release calls backend resource `Dispose` exactly once. Native API
semantics determine physical deletion timing. `Present` is not a completion fence.

## Shutdown order

Dispose in this order:

1. Active frames, encoders, command buffers and public resources.
2. Presentation surface.
3. Graphics device.
4. Native window.
5. Window system.

Reverse-order `using` declarations in the [setup example](README.md#complete-example)
provide this ordering. Resources created after the surface are released before it.

Device shutdown also handles forgotten work: it rejects new calls, cancels active
CPU work/surfaces, calls `WaitIdle`, releases public owners, then disposes the
backend. Shader dependencies ensure pipelines are destroyed before their programs.
Cleanup continues across recoverable errors and reports an aggregate. After
shutdown resources report `IsDisposed`; operational calls throw and repeated
disposal remains harmless.

Do not rely on garbage collection for native cleanup before device shutdown.
Perform disposal on the owning thread, with the window still alive.
