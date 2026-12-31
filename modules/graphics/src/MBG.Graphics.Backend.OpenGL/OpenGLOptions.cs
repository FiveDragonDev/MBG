namespace MBG.Graphics.Backend.OpenGL
{
    public enum OpenGLProfile { Core, Compatibility }

    /// <summary>Immutable context request. One creation attempt; the actual version must be at least RequestedVersion.</summary>
    public sealed record OpenGLOptions
    {
        public Version RequestedVersion { get; init; } = new(3, 3);
        public OpenGLProfile Profile { get; init; } = OpenGLProfile.Core;
        public bool DebugContext { get; init; }
        public bool ForwardCompatible { get; init; } = true;
        public int DepthBits { get; init; } = 24;
        public int StencilBits { get; init; } = 8;
        public bool SrgbCapable { get; init; }
        public int Samples { get; init; }

        public void Validate()
        {
            ArgumentNullException.ThrowIfNull(RequestedVersion);
            if (RequestedVersion < new Version(3, 3) || RequestedVersion.Build != -1 || RequestedVersion.Revision != -1)
                throw new ArgumentException("Request a major/minor OpenGL version >= 3.3.", nameof(RequestedVersion));

            if (!Enum.IsDefined(Profile)) throw new ArgumentOutOfRangeException(nameof(Profile));
            if (Profile == OpenGLProfile.Compatibility && ForwardCompatible)
                throw new ArgumentException("A compatibility profile cannot be forward compatible.");

            ArgumentOutOfRangeException.ThrowIfNegative(DepthBits);
            ArgumentOutOfRangeException.ThrowIfNegative(StencilBits);
            ArgumentOutOfRangeException.ThrowIfNegative(Samples);

            if (Samples == 1) throw new ArgumentException("Samples must be zero (disabled) or at least two.", nameof(Samples));
        }
    }
}
