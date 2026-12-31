using MBG.Graphics.Devices;

namespace MBG.Graphics.Backend.OpenGL
{
    public sealed record OpenGLDeviceInformation : GraphicsDeviceInformation
    {
        public Version ContextVersion { get; init; }
        public OpenGLProfile Profile { get; init; }
        public bool DebugContext { get; init; }
        public bool ForwardCompatible { get; init; }
        public bool DriverSupportsDebugOutput { get; init; }
        public int DepthBits { get; init; }
        public int StencilBits { get; init; }
        public int Samples { get; init; }
        public bool SrgbCapable { get; init; }

        internal OpenGLDeviceInformation(Version contextVersion, string version, string glsl, string vendor,
            string renderer, int textureSize, int textureSlots, int attributes) :
            base("OpenGL", version, glsl, vendor, renderer, textureSize, textureSlots, attributes,
                GraphicsFeatures.IndexedTriangles | GraphicsFeatures.Textures2D | GraphicsFeatures.AlphaBlend | GraphicsFeatures.DepthTest |
                GraphicsFeatures.Samplers | GraphicsFeatures.OrderedResourceUpdates | GraphicsFeatures.AdditionalTopologies)
        {
            ContextVersion = contextVersion;
        }
    }
}
