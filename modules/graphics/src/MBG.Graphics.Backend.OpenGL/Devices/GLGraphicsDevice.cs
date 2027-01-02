using MBG.Graphics.Backend.OpenGL.Resources;
using MBG.Graphics.Commands;
using MBG.Graphics.Devices;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Rendering;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Resources.Textures;
using MBG.Graphics.Resources.Vertices;
using MBG.Platform.Windowing;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using System.Text;

namespace MBG.Graphics.Backend.OpenGL.Devices
{
    public sealed class GLGraphicsDevice : IGraphicsDeviceBackend, IRenderCommandBackend
    {
        private sealed class Bindings : IBindingsContext
        {
            private readonly IOpenGLWindow _window;

            public Bindings(IOpenGLWindow window) => _window = window;

            public nint GetProcAddress(string procName) => _window.GetProcAddress(procName);
        }

        private sealed class Pipeline(GraphicsPipelineDescription description, GLShaderProgramBackend shader, GLBindingLayout bindings) : IGraphicsPipelineBackend
        {
            public VertexLayout VertexLayout => Description.VertexLayout;

            public GraphicsPipelineDescription Description { get; } = description;
            public GLBindingLayout Bindings { get; } = bindings;
            public GLShaderProgramBackend Shader { get; } = shader;

            public void Dispose() { }
        }

        private sealed class SurfaceBackend(GLGraphicsDevice device) : IPresentationSurfaceBackend
        {
            private readonly GLGraphicsDevice _device = device;

            public DrawableInfo GetDrawable()
            {
                _device.ValidateAccess();
                var (width, height) = _device._window.FramebufferSize;
                bool minimized = _device._window.State == WindowState.Minimized;
                return new(minimized ? 0 : width, minimized ? 0 : height,
                    _device._window.FramebufferGeneration, _device.Information.DepthBits > 0);
            }

            public void Present(PresentMode mode) => _device.Present(mode);

            public void Dispose() => _device._surfaceCreated = false;
        }

        public OpenGLDeviceInformation Information { get; }

        GraphicsDeviceInformation IGraphicsDeviceBackend.Information => Information;
        IRenderCommandBackend IGraphicsDeviceBackend.Commands => this;

        internal int MaxTextureSlots => _maxTextureSlots;
        internal int MaxTextureSize { get; }

        private readonly IOpenGLWindow _window;
        private readonly int _vertexArray;
        private readonly int _maxAttributes;
        private readonly int _maxTextureSlots;

        private static readonly HashSet<IOpenGLWindow> _ownedWindows = [];
        private readonly HashSet<int> _enabledAttributes = [];
        private readonly Dictionary<int, int> _textures = [];
        private readonly Dictionary<int, int> _samplers = [];

        private VertexLayout? _layout;
        private GLBufferBackend? _vertices, _indices;
        private int _activeTexture;
        private int _program;
        private int _copyWriteBuffer;
        private bool _vertexArrayBound;
        private readonly GLRenderStateCache _renderState = new(new GLRenderStateSink());
        private int? _swapInterval;
        private bool _isDisposed;
        private int _passFramebuffer;
        private bool _passHasDepth;
        private bool _surfaceCreated;
        private DebugProc? _debugCallback;

        private GLGraphicsDevice(IOpenGLWindow window, OpenGLOptions options)
        {
            _window = window;
            if (!window.HasOpenGLContext)
                throw new ArgumentException("The window has no desktop OpenGL context. Create it through an IOpenGLWindowSystem.", nameof(window));

            MakeCurrent();

            GL.LoadBindings(new Bindings(window));

            _maxAttributes = GL.GetInteger(GetPName.MaxVertexAttribs);
            _maxTextureSlots = GL.GetInteger(GetPName.MaxCombinedTextureImageUnits);
            MaxTextureSize = GL.GetInteger(GetPName.MaxTextureSize);

            Version version = new(GL.GetInteger(GetPName.MajorVersion), GL.GetInteger(GetPName.MinorVersion));
            int flags = GL.GetInteger(GetPName.ContextFlags);

            GL.GetFramebufferAttachmentParameter(FramebufferTarget.Framebuffer, FramebufferAttachment.BackLeft,
                FramebufferParameterName.FramebufferAttachmentColorEncoding, out int encoding);

            int depthBits = GetAttachmentSize(FramebufferAttachment.Depth, FramebufferParameterName.FramebufferAttachmentDepthSize);
            int stencilBits = GetAttachmentSize(FramebufferAttachment.Stencil, FramebufferParameterName.FramebufferAttachmentStencilSize);
            bool debugOutput = version >= new Version(4, 3);
            for (int i = 0; i < GL.GetInteger(GetPName.NumExtensions); i++)
                debugOutput |= GL.GetString(StringNameIndexed.Extensions, i) == "GL_KHR_debug";

            Information = new(version, GL.GetString(StringName.Version), GL.GetString(StringName.ShadingLanguageVersion),
                GL.GetString(StringName.Vendor), GL.GetString(StringName.Renderer), MaxTextureSize, _maxTextureSlots, _maxAttributes)
            {
                Profile = (GL.GetInteger(GetPName.ContextProfileMask) & 1) != 0 ? OpenGLProfile.Core : OpenGLProfile.Compatibility,
                DebugContext = (flags & 2) != 0,
                ForwardCompatible = (flags & 1) != 0,
                DriverSupportsDebugOutput = debugOutput,
                DepthBits = depthBits,
                StencilBits = stencilBits,
                Samples = GL.GetInteger(GetPName.Samples),
                SrgbCapable = encoding == 0x8C40
            };

            ValidateConfiguration(options, Information);

            try
            {
                _vertexArray = GL.GenVertexArray();
                CheckError("vertex array creation");
                GL.Disable(EnableCap.ScissorTest);

                if (options.SrgbCapable) GL.Enable(EnableCap.FramebufferSrgb);
                else GL.Disable(EnableCap.FramebufferSrgb);

                if (options.Samples > 0) GL.Enable(EnableCap.Multisample);
                else GL.Disable(EnableCap.Multisample);

                if (options.DebugContext && debugOutput)
                {
                    _debugCallback = (source, type, id, severity, length, message, user) =>
                    {
                        try { System.Diagnostics.Trace.WriteLine($"OpenGL {severity} ({id}): {System.Runtime.InteropServices.Marshal.PtrToStringAnsi(message, length)}"); }
                        catch { }
                    };

                    GL.DebugMessageCallback(_debugCallback, IntPtr.Zero);
                    GL.Enable(EnableCap.DebugOutput);
                    GL.Enable(EnableCap.DebugOutputSynchronous);
                }

                GL.UseProgram(0);
                GL.BindBuffer(BufferTarget.CopyWriteBuffer, 0);

                for (int slot = 0; slot < _maxTextureSlots; slot++)
                {
                    GL.ActiveTexture(TextureUnit.Texture0 + slot);
                    GL.BindTexture(TextureTarget.Texture2D, 0);
                    GL.BindSampler(slot, 0);
                }
                GL.ActiveTexture(TextureUnit.Texture0);
            }
            catch
            {
                DetachDebugOutput();
                if (_vertexArray != 0) GL.DeleteVertexArray(_vertexArray);
                throw;
            }
        }

        internal static GraphicsDevice CreateGLDevice(IWindow window, OpenGLOptions options)
        {
            ArgumentNullException.ThrowIfNull(window);
            if (window is not IOpenGLWindow glWindow)
                throw new NotSupportedException("This OpenGL adapter requires a window with OpenGL context support.");

            if (!_ownedWindows.Add(glWindow))
                throw new InvalidOperationException("The window's OpenGL context already has a device.");

            try
            {
                GLGraphicsDevice backend = new(glWindow, options);
                try { return new(backend); }
                catch { ((IDisposable)backend).Dispose(); throw; }
            }
            catch
            {
                _ownedWindows.Remove(glWindow);
                throw;
            }
        }

        internal PresentationSurface CreateSurface(GraphicsDevice device, IWindow window)
        {
            ValidateAccess();
            if (!ReferenceEquals(window, _window)) throw new NotSupportedException("Only the device's original window is supported.");
            if (_surfaceCreated) throw new InvalidOperationException("This device already has a surface.");

            PresentationSurface surface = new(device, new SurfaceBackend(this));
            _surfaceCreated = true;
            return surface;
        }

        IBufferBackend IGraphicsDeviceBackend.CreateBuffer(BufferUsage usage, int byteSize, ReadOnlySpan<byte> data, BufferUpdateHint updateHint) =>
            GLBufferBackend.Create(this, usage, byteSize, data, updateHint);
        ITexture2DBackend IGraphicsDeviceBackend.CreateTexture2D(Texture2DDescription description, ReadOnlySpan<byte> data) =>
            GLTexture2DBackend.Create(this, description.Width, description.Height, description.Format, data);
        ISamplerBackend IGraphicsDeviceBackend.CreateSampler(SamplerDescription description) => new GLSamplerBackend(this, description);

        IShaderProgramBackend IGraphicsDeviceBackend.CreateShaderProgram(ShaderCode vertex, ShaderCode fragment)
        {
            if (vertex.Format != ShaderCodeFormat.Glsl || fragment.Format != ShaderCodeFormat.Glsl ||
                vertex.EntryPoint != "main" || fragment.EntryPoint != "main")
                throw new NotSupportedException("OpenGL 3.3 requires GLSL with the main entry point.");
            return GLShaderProgramBackend.Create(this, Encoding.UTF8.GetString(vertex.Data.Span), Encoding.UTF8.GetString(fragment.Data.Span));
        }

        IGraphicsPipelineBackend IGraphicsDeviceBackend.CreatePipeline(GraphicsPipelineDescription description, IShaderProgramBackend shader)
        {
            foreach (var attribute in description.VertexLayout.Attributes)
            {
                if (attribute.Location >= _maxAttributes)
                    throw new ArgumentException("Vertex attribute location exceeds the device limit.");

                if (attribute.Format is >= VertexFormat.F64 and <= VertexFormat.F64x4)
                    throw new NotSupportedException("Double-precision vertex inputs are not supported by this OpenGL 3.3 backend.");
            }

            var program = (GLShaderProgramBackend)shader;
            return new Pipeline(description, program, program.Resolve(description.BindingLayout));
        }

        bool IGraphicsDeviceBackend.SupportsShaderFormat(ShaderCodeFormat format) => format == ShaderCodeFormat.Glsl;

        void IRenderCommandBackend.BeginRenderPass(RenderPassDescription description, ITexture2DBackend? color, ITexture2DBackend? depth, int width, int height)
        {
            MakeCurrent();
            EndPass();

            foreach (int slot in _textures.Keys.ToArray()) BindTexture(slot, 0);
            foreach (int slot in _samplers.Keys.ToArray()) BindSampler(slot, 0);

            _passHasDepth = depth is not null || description.UseSurfaceDepth;

            if (color is not null)
            {
                _passFramebuffer = GL.GenFramebuffer();
                CheckError("framebuffer creation");

                GL.BindFramebuffer(FramebufferTarget.Framebuffer, _passFramebuffer);
                GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
                    TextureTarget.Texture2D, ((GLTexture2DBackend)color).Handle, 0);

                if (depth is not null)
                    GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment,
                        TextureTarget.Texture2D, ((GLTexture2DBackend)depth).Handle, 0);

                GL.DrawBuffer(DrawBufferMode.ColorAttachment0);
                CheckError("framebuffer attachment setup");

                if (GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != FramebufferErrorCode.FramebufferComplete)
                    throw new InvalidOperationException("Offscreen framebuffer is incomplete.");
            }

            GL.Viewport(0, 0, width, height);

            _renderState.PrepareClear();

            ClearBufferMask mask = 0;
            if (description.ColorLoad == AttachmentLoadOperation.Clear)
            {
                var c = description.ClearColor;
                GL.ClearColor(c.X, c.Y, c.Z, c.W);
                mask |= ClearBufferMask.ColorBufferBit;
            }

            if (_passHasDepth && description.DepthLoad == AttachmentLoadOperation.Clear)
            {
                GL.ClearDepth(description.ClearDepth);
                mask |= ClearBufferMask.DepthBufferBit;
            }

            if (mask != 0) GL.Clear(mask);
        }

        void IRenderCommandBackend.EndRenderPass() => EndPass();

        void IRenderCommandBackend.AbortSubmission()
        {
            MakeCurrent();
            EndPass();
        }

        void IRenderCommandBackend.Clear(float red, float green, float blue, float alpha)
        {
            GL.ClearColor(red, green, blue, alpha);
            _renderState.PrepareClear();
            GL.ClearDepth(1);
            GL.Clear(ClearBufferMask.ColorBufferBit | (_passHasDepth ? ClearBufferMask.DepthBufferBit : 0));
        }

        void IRenderCommandBackend.SetViewport(int x, int y, int width, int height) => GL.Viewport(x, y, width, height);

        void IRenderCommandBackend.SetUniform(int slot, IBufferBackend? buffer)
        {
            // if ((uint)slot >= (uint)_maxUniformSlots)
            //    throw new ArgumentOutOfRangeException(nameof(slot), "Uniform slot exceeds the device limit.");

            BindUniform(slot, buffer is null ? 0 : ((GLBufferBackend)buffer).Handle);
        }

        void IRenderCommandBackend.SetTexture(int slot, ITexture2DBackend? texture)
        {
            if ((uint)slot >= (uint)_maxTextureSlots)
                throw new ArgumentOutOfRangeException(nameof(slot), "Texture slot exceeds the device limit.");
            BindTexture(slot, texture is null ? 0 : ((GLTexture2DBackend)texture).Handle);
        }

        void IRenderCommandBackend.SetSampler(int slot, ISamplerBackend? sampler)
        {
            if ((uint)slot >= (uint)_maxTextureSlots) throw new ArgumentOutOfRangeException(nameof(slot));
            BindSampler(slot, sampler is null ? 0 : ((GLSamplerBackend)sampler).Handle);
        }
        void IRenderCommandBackend.DrawIndexed(IGraphicsPipelineBackend pipelineBackend, IBufferBackend vertices, IBufferBackend indices, int indexCount, int indexOffset, IndexFormat indexFormat) =>
            DrawIndexedInternal(pipelineBackend, vertices, indices, indexCount, 1, indexOffset, indexFormat);

        void IRenderCommandBackend.DrawIndexedInstanced(IGraphicsPipelineBackend pipelineBackend, IBufferBackend vertices, IBufferBackend indices, int indexCount, int instanceCount, int indexOffset, IndexFormat indexFormat) =>
            DrawIndexedInternal(pipelineBackend, vertices, indices, indexCount, instanceCount, indexOffset, indexFormat);

        private void DrawIndexedInternal(IGraphicsPipelineBackend pipelineBackend, IBufferBackend vertices, IBufferBackend indices, int indexCount, int instanceCount, int indexOffset, IndexFormat indexFormat)
        {
            var pipeline = (Pipeline)pipelineBackend;
            if (pipeline.Description.DepthState.TestEnabled && !_passHasDepth)
                throw new InvalidOperationException("The render pass has no depth attachment.");

            _renderState.Apply(pipeline.Description.BlendState, pipeline.Description.DepthState, pipeline.Description.RasterizerState);
            bool shortIndices = indexFormat == IndexFormat.UInt16;
            if (!_vertexArrayBound)
            {
                GL.BindVertexArray(_vertexArray);
                _vertexArrayBound = true;
            }
            if (_indices != indices)
            {
                GL.BindBuffer(BufferTarget.ElementArrayBuffer, ((GLBufferBackend)indices).Handle);
                _indices = (GLBufferBackend)indices;
            }

            if (_layout != pipeline.VertexLayout || _vertices != vertices)
            {
                foreach (int location in _enabledAttributes) GL.DisableVertexAttribArray(location);
                _enabledAttributes.Clear();

                // VertexAttribPointer captures ArrayBuffer; ElementArrayBuffer belongs to this VAO.
                if (_vertices != vertices) GL.BindBuffer(BufferTarget.ArrayBuffer, ((GLBufferBackend)vertices).Handle);

                int divisor = pipeline.VertexLayout.InstanceDivisor;
                foreach (var attribute in pipeline.VertexLayout.Attributes)
                {
                    var format = attribute.Format;
                    var type = GetAttributeType(format);

                    if (format.IsInteger())
                        GL.VertexAttribIPointer(attribute.Location, format.GetComponentCount(), (VertexAttribIntegerType)type,
                            pipeline.VertexLayout.StrideInBytes, attribute.OffsetInBytes);
                    else GL.VertexAttribPointer(attribute.Location, format.GetComponentCount(), type, format.IsNormalized(),
                        pipeline.VertexLayout.StrideInBytes, attribute.OffsetInBytes);

                    GL.EnableVertexAttribArray(attribute.Location);
                    GL.VertexAttribDivisor(attribute.Location, divisor);

                    _enabledAttributes.Add(attribute.Location);
                }
                _layout = pipeline.VertexLayout;
                _vertices = (GLBufferBackend)vertices;
            }

            pipeline.Shader.Use(pipeline.Bindings);

            var topology = GetTopology(pipeline.Description.Topology);
            var elementType = shortIndices ? DrawElementsType.UnsignedShort : DrawElementsType.UnsignedInt;
            nint indexOffsetBytes = (nint)checked((long)indexOffset * (shortIndices ? 2 : 4));

            if (instanceCount == 1) GL.DrawElements(topology, indexCount, elementType, indexOffsetBytes);
            else GL.DrawElementsInstanced(topology, indexCount, elementType, indexOffsetBytes, instanceCount);
        }

        void IGraphicsDeviceBackend.WaitIdle()
        {
            MakeCurrent();
            GL.Finish();
        }

        void IDisposable.Dispose()
        {
            if (_isDisposed) return;
            MakeCurrent();

            List<Exception> errors = [];
            try
            {
                try { GL.Finish(); } catch (Exception error) { errors.Add(error); }
                try { EndPass(); } catch (Exception error) { errors.Add(error); }
                try { DetachDebugOutput(); } catch (Exception error) { errors.Add(error); }
                try { GL.DeleteVertexArray(_vertexArray); } catch (Exception error) { errors.Add(error); }
            }
            finally
            {
                _isDisposed = true;
                _ownedWindows.Remove(_window);
                _textures.Clear();
                _samplers.Clear();
                _enabledAttributes.Clear();
                _layout = null;
                _vertices = _indices = null;
            }

            if (errors.Count != 0) throw new AggregateException(errors);
        }

        internal void UseProgram(int handle)
        {
            if (_program == handle) return;
            GL.UseProgram(handle);
            _program = handle;
        }

        internal void BindCopyWriteBuffer(int handle)
        {
            if (_copyWriteBuffer == handle) return;
            GL.BindBuffer(BufferTarget.CopyWriteBuffer, handle);
            _copyWriteBuffer = handle;
        }

        internal void DeleteBuffer(GLBufferBackend buffer)
        {
            MakeCurrent();
            if (_vertices == buffer)
            {
                _vertices = null;
                _layout = null;
            }
            if (_indices == buffer) _indices = null;
            if (_copyWriteBuffer == buffer.Handle) _copyWriteBuffer = 0;
            GL.DeleteBuffer(buffer.Handle);
        }

        internal void DeleteTexture(int handle)
        {
            MakeCurrent();
            foreach (int slot in _textures.Where(pair => pair.Value == handle).Select(pair => pair.Key).ToArray())
                BindTexture(slot, 0);
            GL.DeleteTexture(handle);
        }

        internal void DeleteSampler(int handle)
        {
            MakeCurrent();
            foreach (int slot in _samplers.Where(pair => pair.Value == handle).Select(pair => pair.Key).ToArray())
                BindSampler(slot, 0);
            GL.DeleteSampler(handle);
        }

        internal void DeleteProgram(int handle)
        {
            MakeCurrent();
            if (_program == handle) UseProgram(0);
            GL.DeleteProgram(handle);
        }

        internal void MakeCurrent()
        {
            ValidateAccess();
            _window.MakeContextCurrent();
        }

        void IGraphicsDeviceBackend.ValidateAccess() => ValidateAccess();

        private void ValidateAccess()
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            _ = _window.IsOpen; // Managed thread/lifetime checks only.
        }

        internal static void ValidateConfiguration(OpenGLOptions request, OpenGLDeviceInformation actual)
        {
            if (actual.ContextVersion < request.RequestedVersion || actual.Profile != request.Profile ||
                actual.DebugContext != request.DebugContext || actual.ForwardCompatible != request.ForwardCompatible ||
                actual.DepthBits < request.DepthBits || actual.StencilBits < request.StencilBits ||
                (request.SrgbCapable && !actual.SrgbCapable) ||
                (request.Samples == 0 ? actual.Samples != 0 : actual.Samples < request.Samples))
                throw new NotSupportedException($"OpenGL context does not satisfy the request {request}. Actual: {actual}.");
        }

        internal static void CheckError(string operation)
        {
            var error = GL.GetError();
            if (error == ErrorCode.NoError) return;
            List<ErrorCode> errors = [error];
            while ((error = GL.GetError()) != ErrorCode.NoError) errors.Add(error);
            throw new InvalidOperationException($"OpenGL {operation} failed: {string.Join(", ", errors)}.");
        }

        private void Present(PresentMode mode)
        {
            MakeCurrent();
            int interval = mode == PresentMode.VSync ? 1 : 0;

            if (_swapInterval != interval)
            {
                _window.SetSwapInterval(interval);
                _swapInterval = interval;
            }

            _window.SwapBuffers();
        }

        private void EndPass()
        {
            int framebuffer = _passFramebuffer;
            _passFramebuffer = 0;
            _passHasDepth = false;
            try { GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0); }
            finally { if (framebuffer != 0) GL.DeleteFramebuffer(framebuffer); }
        }

        private void BindUniform(int slot, int handle)
        {
            GL.BindBufferBase(BufferRangeTarget.UniformBuffer, slot, handle);
        }

        private void BindTexture(int slot, int handle)
        {
            if (_textures.GetValueOrDefault(slot) == handle) return;
            if (_activeTexture != slot)
            {
                GL.ActiveTexture(TextureUnit.Texture0 + slot);
                _activeTexture = slot;
            }
            GL.BindTexture(TextureTarget.Texture2D, handle);
            if (handle == 0) _textures.Remove(slot);
            else _textures[slot] = handle;
        }

        private void BindSampler(int slot, int handle)
        {
            if (_samplers.GetValueOrDefault(slot) == handle) return;
            GL.BindSampler(slot, handle);
            if (handle == 0) _samplers.Remove(slot);
            else _samplers[slot] = handle;
        }

        private static int GetAttachmentSize(FramebufferAttachment attachment, FramebufferParameterName sizeParameter)
        {
            GL.GetFramebufferAttachmentParameter(FramebufferTarget.Framebuffer, attachment,
                FramebufferParameterName.FramebufferAttachmentObjectType, out int type);

            if (type == 0) return 0; // GL_NONE: querying a size would generate INVALID_OPERATION.
            GL.GetFramebufferAttachmentParameter(FramebufferTarget.Framebuffer, attachment, sizeParameter, out int size);
            return size;
        }

        private static PrimitiveType GetTopology(PrimitiveTopology topology) => topology switch
        {
            PrimitiveTopology.Triangles => PrimitiveType.Triangles,
            PrimitiveTopology.TriangleStrip => PrimitiveType.TriangleStrip,
            PrimitiveTopology.Lines => PrimitiveType.Lines,
            PrimitiveTopology.LineStrip => PrimitiveType.LineStrip,
            PrimitiveTopology.Points => PrimitiveType.Points,
            _ => throw new ArgumentOutOfRangeException(nameof(topology))
        };
        private static VertexAttribPointerType GetAttributeType(VertexFormat format) => format switch
        {
            >= VertexFormat.F16 and <= VertexFormat.F16x4 => VertexAttribPointerType.HalfFloat,
            >= VertexFormat.F32 and <= VertexFormat.F32x4 => VertexAttribPointerType.Float,
            >= VertexFormat.F64 and <= VertexFormat.F64x4 => VertexAttribPointerType.Double,

            >= VertexFormat.UN8 and <= VertexFormat.UN8x4 or
            >= VertexFormat.U8 and <= VertexFormat.U8x4 => VertexAttribPointerType.UnsignedByte,

            >= VertexFormat.SN8 and <= VertexFormat.SN8x4 or
            >= VertexFormat.I8 and <= VertexFormat.I8x4 => VertexAttribPointerType.Byte,

            >= VertexFormat.UN16 and <= VertexFormat.UN16x4 or
            >= VertexFormat.U16 and <= VertexFormat.U16x4 => VertexAttribPointerType.UnsignedShort,

            >= VertexFormat.SN16 and <= VertexFormat.SN16x4 or
            >= VertexFormat.I16 and <= VertexFormat.I16x4 => VertexAttribPointerType.Short,

            >= VertexFormat.U32 and <= VertexFormat.U32x4 => VertexAttribPointerType.UnsignedInt,
            >= VertexFormat.I32 and <= VertexFormat.I32x4 => VertexAttribPointerType.Int,

            VertexFormat.UN10_10_10_2 => VertexAttribPointerType.UnsignedInt2101010Rev,
            VertexFormat.SN10_10_10_2 => VertexAttribPointerType.Int2101010Rev,

            _ => throw new NotSupportedException($"Unsupported vertex format: {format}.")
        };

        private void DetachDebugOutput()
        {
            if (_debugCallback is null) return;

            GL.DebugMessageCallback(null!, IntPtr.Zero);
            GC.KeepAlive(_debugCallback);
            _debugCallback = null;
        }
    }
}
