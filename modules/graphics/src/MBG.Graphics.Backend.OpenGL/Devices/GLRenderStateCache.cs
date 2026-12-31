using MBG.Graphics.Pipelines;
using OpenTK.Graphics.OpenGL4;

namespace MBG.Graphics.Backend.OpenGL.Devices
{
    internal interface IGLRenderStateSink
    {
        void Blend(BlendState state);
        void Depth(DepthState state);
        void Rasterizer(RasterizerState state);
        void DepthWrite(bool enabled);
        void ColorWrite(ColorWriteMask mask);
    }

    internal sealed class GLRenderStateCache(IGLRenderStateSink sink)
    {
        private BlendState? _blend;
        private DepthState? _depth;
        private RasterizerState? _rasterizer;
        private bool? _depthWrite;
        private ColorWriteMask? _colorWrite;

        internal void Apply(BlendState blend, DepthState depth, RasterizerState rasterizer)
        {
            if (_blend != blend)
            {
                sink.Blend(blend);
                _blend = blend;
            }
            if (_depth != depth)
            {
                sink.Depth(depth);
                _depth = depth;
            }
            if (_rasterizer != rasterizer)
            {
                sink.Rasterizer(rasterizer);
                _rasterizer = rasterizer;
            }
            SetWrites(depth.WriteEnabled, blend.WriteMask);
        }

        internal void PrepareClear() => SetWrites(true, ColorWriteMask.All);

        private void SetWrites(bool depth, ColorWriteMask color)
        {
            if (_depthWrite != depth)
            {
                sink.DepthWrite(depth);
                _depthWrite = depth;
            }
            if (_colorWrite != color)
            {
                sink.ColorWrite(color);
                _colorWrite = color;
            }
        }
    }

    internal sealed class GLRenderStateSink : IGLRenderStateSink
    {
        public void Blend(BlendState state)
        {
            if (state.Enabled) GL.Enable(EnableCap.Blend);
            else GL.Disable(EnableCap.Blend);

            GL.BlendEquationSeparate(GetOperation(state.ColorOperation), GetOperation(state.AlphaOperation));
            GL.BlendFuncSeparate((BlendingFactorSrc)GetFactor(state.SourceColor), (BlendingFactorDest)GetFactor(state.DestinationColor),
                (BlendingFactorSrc)GetFactor(state.SourceAlpha), (BlendingFactorDest)GetFactor(state.DestinationAlpha));
        }

        public void Depth(DepthState state)
        {
            if (state.TestEnabled) GL.Enable(EnableCap.DepthTest);
            else GL.Disable(EnableCap.DepthTest);

            GL.DepthFunc(state.Compare switch
            {
                CompareOperation.Never => DepthFunction.Never,
                CompareOperation.Less => DepthFunction.Less,
                CompareOperation.Equal => DepthFunction.Equal,
                CompareOperation.LessOrEqual => DepthFunction.Lequal,
                CompareOperation.Greater => DepthFunction.Greater,
                CompareOperation.NotEqual => DepthFunction.Notequal,
                CompareOperation.GreaterOrEqual => DepthFunction.Gequal,
                CompareOperation.Always => DepthFunction.Always,
                _ => throw new ArgumentOutOfRangeException(nameof(state))
            });
        }

        public void Rasterizer(RasterizerState state)
        {
            if (state.CullMode == CullMode.None) GL.Disable(EnableCap.CullFace);
            else GL.Enable(EnableCap.CullFace);

            GL.CullFace(state.CullMode == CullMode.Front ? TriangleFace.Front : TriangleFace.Back);
            GL.FrontFace(state.FrontFace == FrontFace.Clockwise ? FrontFaceDirection.Cw : FrontFaceDirection.Ccw);
        }

        public void DepthWrite(bool enabled) => GL.DepthMask(enabled);
        public void ColorWrite(ColorWriteMask mask) => GL.ColorMask((mask & ColorWriteMask.Red) != 0,
            (mask & ColorWriteMask.Green) != 0, (mask & ColorWriteMask.Blue) != 0, (mask & ColorWriteMask.Alpha) != 0);

        private static BlendEquationMode GetOperation(BlendOperation operation) => operation switch
        {
            BlendOperation.Add => BlendEquationMode.FuncAdd,
            BlendOperation.Subtract => BlendEquationMode.FuncSubtract,
            BlendOperation.ReverseSubtract => BlendEquationMode.FuncReverseSubtract,
            BlendOperation.Min => BlendEquationMode.Min,
            BlendOperation.Max => BlendEquationMode.Max,
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };

        private static BlendingFactor GetFactor(BlendFactor factor) => factor switch
        {
            BlendFactor.Zero => BlendingFactor.Zero,
            BlendFactor.One => BlendingFactor.One,
            BlendFactor.SourceColor => BlendingFactor.SrcColor,
            BlendFactor.OneMinusSourceColor => BlendingFactor.OneMinusSrcColor,
            BlendFactor.DestinationColor => BlendingFactor.DstColor,
            BlendFactor.OneMinusDestinationColor => BlendingFactor.OneMinusDstColor,
            BlendFactor.SourceAlpha => BlendingFactor.SrcAlpha,
            BlendFactor.OneMinusSourceAlpha => BlendingFactor.OneMinusSrcAlpha,
            BlendFactor.DestinationAlpha => BlendingFactor.DstAlpha,
            BlendFactor.OneMinusDestinationAlpha => BlendingFactor.OneMinusDstAlpha,
            _ => throw new ArgumentOutOfRangeException(nameof(factor))
        };
    }
}
