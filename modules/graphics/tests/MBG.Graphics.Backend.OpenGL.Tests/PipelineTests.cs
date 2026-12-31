using MBG.Graphics.Backend.OpenGL.Devices;
using MBG.Graphics.Backend.OpenGL.Resources;
using MBG.Graphics.Pipelines;
using Xunit;

namespace MBG.Graphics.Backend.OpenGL.Tests
{
    public class PipelineTests
    {
        private sealed class Sink : IGLRenderStateSink
        {
            public List<object> Calls { get; } = [];
            public void Blend(BlendState state) => Calls.Add(state);
            public void Depth(DepthState state) => Calls.Add(state);
            public void Rasterizer(RasterizerState state) => Calls.Add(state);
            public void DepthWrite(bool enabled) => Calls.Add(enabled);
            public void ColorWrite(ColorWriteMask mask) => Calls.Add(mask);
        }

        [Fact]
        public void SharedProgramMappingsRestoreAAfterCompatibleAndDifferentLayouts()
        {
            GLTextureInput[] inputs = [new("image", 5, true), new("detail", 8, true)];
            GLBindingLayout first = new(new(new("image", 0), new("detail", 1)), inputs, 8);
            GLBindingLayout compatible = new(new(new("detail", 1), new("image", 0)), inputs, 8);
            GLBindingLayout different = new(new(new("image", 3), new("detail", 2)), inputs, 8);
            Dictionary<int, int> programUniforms = [];
            void Set(int location, int slot) => programUniforms[location] = slot;
            first.Apply(Set);
            Assert.Equal(0, programUniforms[5]);
            compatible.Apply(Set);
            Assert.Equal(1, programUniforms[8]);
            different.Apply(Set);
            Assert.Equal(3, programUniforms[5]);
            Assert.Equal(2, programUniforms[8]);
            first.Apply(Set);
            Assert.Equal(0, programUniforms[5]);
            Assert.Equal(1, programUniforms[8]);
        }

        [Fact]
        public void ResolveRejectsInactiveMissingUnsupportedInputsAndLimits()
        {
            GLTextureInput[] inputs = [new("image", 5, true)];
            Assert.Throws<ArgumentException>(() => new GLBindingLayout(PipelineLayout.Empty, inputs, 8));
            Assert.Throws<ArgumentException>(() => new GLBindingLayout(new(new TextureBinding("optimizedOut", 0)), inputs, 8));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GLBindingLayout(new(new TextureBinding("image", 8)), inputs, 8));
            Assert.Throws<NotSupportedException>(() => new GLBindingLayout(new(new TextureBinding("image", 0)), [new("image", 5, false)], 8));
            Assert.Throws<ArgumentException>(() => new GLBindingLayout(new(new TextureBinding("image", 0)), [new("image", -1, true)], 8));
        }

        [Fact]
        public void StateTransitionsAndClearRestoreMasksEvenForTheSamePipeline()
        {
            Sink sink = new();
            GLRenderStateCache cache = new(sink);
            var blend = BlendState.AlphaBlend with { WriteMask = ColorWriteMask.Red, ColorOperation = BlendOperation.ReverseSubtract };
            var depth = DepthState.ReadOnly with { Compare = CompareOperation.Greater };
            var rasterizer = RasterizerState.CullBack with { FrontFace = FrontFace.Clockwise };
            cache.Apply(blend, depth, rasterizer);
            Assert.Equal(new object[] { blend, depth, rasterizer, false, ColorWriteMask.Red }, sink.Calls);
            sink.Calls.Clear();
            cache.Apply(blend with { }, depth with { }, rasterizer with { });
            Assert.Empty(sink.Calls);
            cache.PrepareClear();
            cache.Apply(blend, depth, rasterizer);
            Assert.Equal(new object[] { true, ColorWriteMask.All, false, ColorWriteMask.Red }, sink.Calls);
            sink.Calls.Clear();
            cache.Apply(BlendState.Opaque, DepthState.ReadWrite, RasterizerState.CullNone);
            Assert.Equal(new object[] { BlendState.Opaque, DepthState.ReadWrite, RasterizerState.CullNone, true, ColorWriteMask.All }, sink.Calls);
            sink.Calls.Clear();
            cache.Apply(BlendState.AlphaBlend, DepthState.Disabled, RasterizerState.CullBack);
            Assert.Equal(new object[] { BlendState.AlphaBlend, DepthState.Disabled, RasterizerState.CullBack, false }, sink.Calls);
        }
    }
}
