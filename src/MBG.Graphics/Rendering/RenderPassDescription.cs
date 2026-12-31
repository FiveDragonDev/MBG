using MBG.Graphics.Resources.Textures;

namespace MBG.Graphics.Rendering
{
    public enum AttachmentLoadOperation { Load, Clear, DontCare }
    public enum AttachmentStoreOperation { Store, DontCare }

    /// <summary>One color attachment and optional Depth32Float texture or drawable depth.
    /// Texture attachments are single-level and single-sampled. DontCare contents are undefined.</summary>
    public sealed record RenderPassDescription
    {
        public PresentationTarget? PresentationTarget { get; }
        public Texture2D? ColorTexture { get; }
        public Texture2D? DepthTexture { get; init; }
        public bool UseSurfaceDepth { get; init; }
        public AttachmentLoadOperation ColorLoad { get; init; } = AttachmentLoadOperation.Load;
        public AttachmentStoreOperation ColorStore { get; init; } = AttachmentStoreOperation.Store;
        public System.Numerics.Vector4 ClearColor { get; init; }
        public AttachmentLoadOperation DepthLoad { get; init; } = AttachmentLoadOperation.Load;
        public AttachmentStoreOperation DepthStore { get; init; } = AttachmentStoreOperation.Store;
        public float ClearDepth { get; init; } = 1;

        public RenderPassDescription(PresentationTarget target) => PresentationTarget = target ?? throw new ArgumentNullException(nameof(target));
        public RenderPassDescription(Texture2D target) => ColorTexture = target ?? throw new ArgumentNullException(nameof(target));
    }
}
