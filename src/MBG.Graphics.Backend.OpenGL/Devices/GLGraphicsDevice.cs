using MBG.Graphics.Backend.OpenGL.Resources;
using MBG.Graphics.Devices;
using MBG.Graphics.Commands;
using MBG.Graphics.Resources.Buffers;
using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Pipelines;
using MBG.Graphics.Resources.Vertices;
using MBG.Graphics.Resources.Textures;
using MBG.Platform.Windows;
using MBG.Platform.Windows.GLFWBackend;
using Hexa.NET.GLFW;
using System.Text;
using OpenTK;
using OpenTK.Graphics.OpenGL4;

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

        IRenderCommandBackend IGraphicsDeviceBackend.Commands => this;

        private readonly HashSet<int> _enabledAttributes = [];
        private readonly HashSet<int> _textureSlots = [];

        private readonly GLFWWindow _window;
        
        private readonly int _vertexArray;
        private readonly int _maxAttributes;
        private readonly int _maxTextureSlots;

        private GLGraphicsDevice(GLFWWindow window)
        {
            _window = window;
            if (GLFW.GetWindowAttrib(window.Handle, GLFW.GLFW_CLIENT_API) != GLFW.GLFW_OPENGL_API)
                throw new ArgumentException("Create this window using GLGraphicsDevice.ConfigureWindow.", nameof(window));

            MakeCurrent();
            
            GL.LoadBindings(new Bindings());
            
            _vertexArray = GL.GenVertexArray();
            _maxAttributes = GL.GetInteger(GetPName.MaxVertexAttribs);
            _maxTextureSlots = GL.GetInteger(GetPName.MaxCombinedTextureImageUnits);
        }

        /// <summary>Pass to GLFWWindowSystem at application composition time.</summary>
        public static void ConfigureWindow()
        {
            GLFW.WindowHint(GLFW.GLFW_CLIENT_API, GLFW.GLFW_OPENGL_API);

            GLFW.WindowHint(GLFW.GLFW_CONTEXT_VERSION_MAJOR, 3);
            GLFW.WindowHint(GLFW.GLFW_CONTEXT_VERSION_MINOR, 3);
            
            GLFW.WindowHint(GLFW.GLFW_OPENGL_PROFILE, GLFW.GLFW_OPENGL_CORE_PROFILE);

            GLFW.WindowHint(GLFW.GLFW_OPENGL_FORWARD_COMPAT, GLFW.GLFW_TRUE);
        }

        public static GraphicsDevice CreateGLDevice(IWindow window)
        {
            ArgumentNullException.ThrowIfNull(window);
            if (window is not GLFWWindow glfwWindow)
                throw new NotSupportedException("This OpenGL adapter requires a GLFW window.");

            return new(new GLGraphicsDevice(glfwWindow));
        }

        IBufferBackend IGraphicsDeviceBackend.CreateBuffer<T>(BufferUsage usage, ReadOnlySpan<T> data) =>
            GLBufferBackend.Create(usage, data);

        ITexture2DBackend IGraphicsDeviceBackend.CreateTexture2D(int width, int height, TextureFormat format,
            ReadOnlySpan<byte> data, TextureFilter filter, TextureAddressMode addressMode) =>
            GLTexture2DBackend.Create(width, height, format, data, filter, addressMode);

        IShaderProgramBackend IGraphicsDeviceBackend.CreateShaderProgram(ShaderCode vertex, ShaderCode fragment)
        {
            if (vertex.Format != ShaderCodeFormat.Glsl || fragment.Format != ShaderCodeFormat.Glsl ||
                vertex.EntryPoint != "main" || fragment.EntryPoint != "main")
                throw new NotSupportedException("OpenGL 3.3 requires GLSL with the main entry point.");
            return GLShaderProgramBackend.Create(Encoding.UTF8.GetString(vertex.Data.Span), Encoding.UTF8.GetString(fragment.Data.Span));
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
            GLFW.SwapInterval(mode == PresentMode.VSync ? 1 : 0);
            GLFW.SwapBuffers(_window.Handle);
        }

        void IGraphicsDeviceBackend.ValidateAccess() => MakeCurrent();
        bool IGraphicsDeviceBackend.SupportsShaderFormat(ShaderCodeFormat format) => format == ShaderCodeFormat.Glsl;

        void IRenderCommandBackend.BeginFrame(int width, int height)
        {
            foreach (int slot in _textureSlots)
            {
                GL.ActiveTexture(TextureUnit.Texture0 + slot);
                GL.BindTexture(TextureTarget.Texture2D, 0);
            }
            _textureSlots.Clear();
            GL.Viewport(0, 0, width, height);
        }
        void IRenderCommandBackend.EndFrame() { }

        void IRenderCommandBackend.Clear(float red, float green, float blue, float alpha)
        {
            GL.ClearColor(red, green, blue, alpha);
            GL.DepthMask(true);
            GL.ClearDepth(1);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        }

        void IRenderCommandBackend.SetViewport(int x, int y, int width, int height) => GL.Viewport(x, y, width, height);

        void IRenderCommandBackend.SetTexture(int slot, ITexture2DBackend? texture)
        {
            if ((uint)slot >= (uint)_maxTextureSlots)
                throw new ArgumentOutOfRangeException(nameof(slot), "Texture slot exceeds the device limit.");
            GL.ActiveTexture(TextureUnit.Texture0 + slot);
            GL.BindTexture(TextureTarget.Texture2D, texture is null ? 0 : ((GLTexture2DBackend)texture).Handle);
            if (texture is null) _textureSlots.Remove(slot);
            else _textureSlots.Add(slot);
        }

        void IRenderCommandBackend.DrawIndexed(IGraphicsPipelineBackend pipelineBackend, IBufferBackend vertices,
            IBufferBackend indices, int indexCount, int indexOffset, IndexFormat indexFormat)
        {
            var pipeline = (Pipeline)pipelineBackend;

            if (pipeline.BlendState == BlendState.AlphaBlend)
            {
                GL.Enable(EnableCap.Blend);
                GL.BlendEquation(BlendEquationMode.FuncAdd);
                GL.BlendFuncSeparate(BlendingFactorSrc.SrcAlpha, BlendingFactorDest.OneMinusSrcAlpha,
                    BlendingFactorSrc.One, BlendingFactorDest.OneMinusSrcAlpha);
            }
            else GL.Disable(EnableCap.Blend);

            if (pipeline.DepthState == DepthState.Disabled) GL.Disable(EnableCap.DepthTest);
            else GL.Enable(EnableCap.DepthTest);

            GL.DepthFunc(DepthFunction.Less);
            GL.DepthMask(pipeline.DepthState == DepthState.ReadWrite);
            bool shortIndices = indexFormat == IndexFormat.UInt16;
            GL.BindVertexArray(_vertexArray);

            foreach (int location in _enabledAttributes) GL.DisableVertexAttribArray(location);
            _enabledAttributes.Clear();
            
            GL.BindBuffer(BufferTarget.ArrayBuffer, ((GLBufferBackend)vertices).Handle);
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, ((GLBufferBackend)indices).Handle);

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

            pipeline.Shader.Use();
            
            GL.DrawElements(PrimitiveType.Triangles, indexCount,
                shortIndices ? DrawElementsType.UnsignedShort : DrawElementsType.UnsignedInt,
                (nint)checked((long)indexOffset * (shortIndices ? 2 : 4)));

            GL.BindVertexArray(0);
            GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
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

        private void MakeCurrent() => GLFW.MakeContextCurrent(_window.Handle);

        void IDisposable.Dispose()
        {
            GL.Finish();
            GL.DeleteVertexArray(_vertexArray);
        }
    }
}
