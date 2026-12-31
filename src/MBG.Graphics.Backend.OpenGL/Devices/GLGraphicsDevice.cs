using MBG.Graphics.Backend.OpenGL.Resources;
using MBG.Graphics.Devices;
using MBG.Graphics.Commands;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Resources.Vertices;
using MBG.Graphics.Resources.Textures;
using MBG.Platform.Windowing;
using Hexa.NET.GLFW;
using System.Text;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using MBG.Platform.Windowing.GLFWBackend;

namespace MBG.Graphics.Backend.OpenGL.Devices
{
    public sealed class GLGraphicsDevice : IGraphicsDeviceBackend, IRenderCommandBackend
    {
        private sealed class Bindings : IBindingsContext
        {
            public unsafe nint GetProcAddress(string procName) => (nint)GLFW.GetProcAddress(procName);
        }

        private sealed class Pipeline(VertexLayout layout, GLShaderProgramBackend shader,
            BlendState blendState, DepthState depthState) : IGraphicsPipelineBackend
        {
            public VertexLayout VertexLayout { get; } = layout;
            public GLShaderProgramBackend Shader { get; } = shader;

            public BlendState BlendState { get; } = blendState;
            public DepthState DepthState { get; } = depthState;

            public void Dispose() { }
        }


        GraphicsDeviceInformation IGraphicsDeviceBackend.Information => Information;
        IRenderCommandBackend IGraphicsDeviceBackend.Commands => this;

        internal int MaxTextureSlots => _maxTextureSlots;
        internal int MaxTextureSize { get; }

        public OpenGLDeviceInformation Information { get; }

        private readonly HashSet<int> _enabledAttributes = [];
        private readonly Dictionary<int, int> _textures = [];
        private readonly Dictionary<int, int> _samplers = [];

        private VertexLayout? _layout;
        private GLBufferBackend? _vertices, _indices;

        private int _activeTexture;
        private int _program;
        private int _copyWriteBuffer;
        private bool _vertexArrayBound;
        private BlendState? _blend;
        private DepthState? _depth;
        private bool? _depthWrite;
        private int? _swapInterval;
        private bool _disposed;

        private readonly int _vertexArray;
        private readonly int _maxAttributes;
        private readonly int _maxTextureSlots;

        private DebugProc? _debugCallback;
        private readonly GLFWWindow _window;

        private GLGraphicsDevice(GLFWWindow window, OpenGLOptions options)
        {
            _window = window;
            if (GLFW.GetWindowAttrib(window.Handle, GLFW.GLFW_CLIENT_API) != GLFW.GLFW_OPENGL_API)
                throw new ArgumentException("The window has no desktop OpenGL context. Create it using OpenGLBackend.CreateWindowSystem().", nameof(window));

            MakeCurrent();

            GL.LoadBindings(new Bindings());

            _maxAttributes = GL.GetInteger(GetPName.MaxVertexAttribs);
            _maxTextureSlots = GL.GetInteger(GetPName.MaxCombinedTextureImageUnits);
            MaxTextureSize = GL.GetInteger(GetPName.MaxTextureSize);

            var version = new Version(GL.GetInteger(GetPName.MajorVersion), GL.GetInteger(GetPName.MinorVersion));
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

        private static int GetAttachmentSize(FramebufferAttachment attachment, FramebufferParameterName sizeParameter)
        {
            GL.GetFramebufferAttachmentParameter(FramebufferTarget.Framebuffer, attachment,
                FramebufferParameterName.FramebufferAttachmentObjectType, out int type);

            if (type == 0) return 0; // GL_NONE: querying a size would generate INVALID_OPERATION.
            GL.GetFramebufferAttachmentParameter(FramebufferTarget.Framebuffer, attachment, sizeParameter, out int size);
            return size;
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

        internal static GraphicsDevice CreateGLDevice(IWindow window, OpenGLOptions options)
        {
            ArgumentNullException.ThrowIfNull(window);
            if (window is not GLFWWindow glfwWindow)
                throw new NotSupportedException("This OpenGL adapter requires a GLFW window.");

            var previous = GLFW.GetCurrentContext();
            try
            {
                var backend = new GLGraphicsDevice(glfwWindow, options);
                try { return new(backend); }
                catch { ((IDisposable)backend).Dispose(); throw; }
            }
            catch
            {
                GLFW.MakeContextCurrent(previous);
                throw;
            }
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

        IGraphicsPipelineBackend IGraphicsDeviceBackend.CreatePipeline(VertexLayout layout, IShaderProgramBackend shader,
            BlendState blendState, DepthState depthState)
        {
            foreach (var attribute in layout.Attributes)
            {
                if (attribute.Location >= _maxAttributes)
                    throw new ArgumentException("Vertex attribute location exceeds the device limit.");

                if (attribute.Format is >= VertexFormat.F64 and <= VertexFormat.F64x4)
                    throw new NotSupportedException("Double-precision vertex inputs are not supported by this OpenGL 3.3 backend.");
            }

            return new Pipeline(layout, (GLShaderProgramBackend)shader, blendState, depthState);
        }

        void IGraphicsDeviceBackend.Present(PresentMode mode)
        {
            MakeCurrent();
            int interval = mode == PresentMode.VSync ? 1 : 0;

            if (_swapInterval != interval)
            {
                GLFW.SwapInterval(interval);
                _swapInterval = interval;
            }

            GLFW.SwapBuffers(_window.Handle);
        }

        void IGraphicsDeviceBackend.ValidateAccess() => ValidateAccess();
        private void ValidateAccess()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _ = _window.Handle; // Managed thread/lifetime checks only.
        }
        bool IGraphicsDeviceBackend.SupportsShaderFormat(ShaderCodeFormat format) => format == ShaderCodeFormat.Glsl;

        void IRenderCommandBackend.BeginFrame(int width, int height)
        {
            MakeCurrent();
            foreach (int slot in _textures.Keys.ToArray()) BindTexture(slot, 0);
            foreach (int slot in _samplers.Keys.ToArray()) BindSampler(slot, 0);
            GL.Viewport(0, 0, width, height);
        }
        void IRenderCommandBackend.EndFrame() { }

        void IRenderCommandBackend.Clear(float red, float green, float blue, float alpha)
        {
            GL.ClearColor(red, green, blue, alpha);
            SetDepthWrite(true);
            GL.ClearDepth(1);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        }

        void IRenderCommandBackend.SetViewport(int x, int y, int width, int height) => GL.Viewport(x, y, width, height);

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

        private void BindSampler(int slot, int handle)
        {
            if (_samplers.GetValueOrDefault(slot) == handle) return;
            GL.BindSampler(slot, handle);
            if (handle == 0) _samplers.Remove(slot);
            else _samplers[slot] = handle;
        }

        internal void DeleteSampler(int handle)
        {
            MakeCurrent();
            foreach (int slot in _samplers.Where(pair => pair.Value == handle).Select(pair => pair.Key).ToArray())
                BindSampler(slot, 0);
            GL.DeleteSampler(handle);
        }

        void IRenderCommandBackend.DrawIndexed(IGraphicsPipelineBackend pipelineBackend, IBufferBackend vertices,
            IBufferBackend indices, int indexCount, int indexOffset, IndexFormat indexFormat)
        {
            var pipeline = (Pipeline)pipelineBackend;

            if (_blend != pipeline.BlendState)
            {
                if (pipeline.BlendState == BlendState.AlphaBlend)
                {
                    GL.Enable(EnableCap.Blend);
                    GL.BlendEquation(BlendEquationMode.FuncAdd);
                    GL.BlendFuncSeparate(BlendingFactorSrc.SrcAlpha, BlendingFactorDest.OneMinusSrcAlpha,
                        BlendingFactorSrc.One, BlendingFactorDest.OneMinusSrcAlpha);
                }
                else GL.Disable(EnableCap.Blend);
                _blend = pipeline.BlendState;
            }

            if (_depth != pipeline.DepthState)
            {
                if (pipeline.DepthState == DepthState.Disabled) GL.Disable(EnableCap.DepthTest);
                else GL.Enable(EnableCap.DepthTest);
                GL.DepthFunc(DepthFunction.Less);
                _depth = pipeline.DepthState;
            }

            SetDepthWrite(pipeline.DepthState == DepthState.ReadWrite);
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
                    GL.VertexAttribDivisor(attribute.Location, 0);

                    _enabledAttributes.Add(attribute.Location);
                }
                _layout = pipeline.VertexLayout;
                _vertices = (GLBufferBackend)vertices;
            }

            pipeline.Shader.Use();

            GL.DrawElements(PrimitiveType.Triangles, indexCount,
                shortIndices ? DrawElementsType.UnsignedShort : DrawElementsType.UnsignedInt,
                (nint)checked((long)indexOffset * (shortIndices ? 2 : 4)));
        }

        private void SetDepthWrite(bool enabled)
        {
            if (_depthWrite == enabled) return;
            GL.DepthMask(enabled);
            _depthWrite = enabled;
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
            if (_vertices == buffer) { _vertices = null; _layout = null; }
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

        internal void DeleteProgram(int handle)
        {
            MakeCurrent();
            if (_program == handle) UseProgram(0);
            GL.DeleteProgram(handle);
        }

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

        internal void MakeCurrent()
        {
            ValidateAccess();
            GLFW.MakeContextCurrent(_window.Handle);
        }

        private void DetachDebugOutput()
        {
            if (_debugCallback is null) return;

            GL.DebugMessageCallback(null!, IntPtr.Zero);
            GC.KeepAlive(_debugCallback);
            _debugCallback = null;
        }

        void IGraphicsDeviceBackend.WaitIdle()
        {
            MakeCurrent();
            GL.Finish();
        }

        void IDisposable.Dispose()
        {
            if (_disposed) return;
            MakeCurrent();

            List<Exception> errors = [];
            try
            {
                try { GL.Finish(); } catch (Exception error) { errors.Add(error); }
                try { DetachDebugOutput(); } catch (Exception error) { errors.Add(error); }
                try { GL.DeleteVertexArray(_vertexArray); } catch (Exception error) { errors.Add(error); }
            }
            finally { _disposed = true; }

            if (errors.Count != 0) throw new AggregateException(errors);
        }
    }
}
