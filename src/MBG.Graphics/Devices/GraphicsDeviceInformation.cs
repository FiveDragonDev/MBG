namespace MBG.Graphics.Devices
{
    [Flags]
    public enum GraphicsFeatures
    {
        None = 0,
        IndexedTriangles = 1,
        Textures2D = 2,
        AlphaBlend = 4,
        DepthTest = 8,
        Samplers = 16,
        OrderedResourceUpdates = 32,
        AdditionalTopologies = 64,
    }

    /// <summary>Snapshot of driver limits and features actually implemented by the backend.</summary>
    public record GraphicsDeviceInformation(string Api, string Version, string ShaderLanguageVersion,
        string Vendor, string Renderer, int MaxTextureSize, int MaxTextureSlots, int MaxVertexAttributes,
        GraphicsFeatures ImplementedFeatures);
}
