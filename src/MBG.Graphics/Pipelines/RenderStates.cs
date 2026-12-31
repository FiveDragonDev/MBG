namespace MBG.Graphics.Pipelines
{
    public enum BlendFactor
    {
        Zero, One,
        SourceColor, OneMinusSourceColor,
        DestinationColor, OneMinusDestinationColor,
        SourceAlpha, OneMinusSourceAlpha,
        DestinationAlpha, OneMinusDestinationAlpha
    }

    public enum BlendOperation { Add, Subtract, ReverseSubtract, Min, Max }

    [Flags]
    public enum ColorWriteMask { None = 0, Red = 1, Green = 2, Blue = 4, Alpha = 8, All = 15 }
    
    public enum CompareOperation { Never, Less, Equal, LessOrEqual, Greater, NotEqual, GreaterOrEqual, Always }
    
    public enum CullMode { None, Front, Back }
    
    public enum FrontFace { CounterClockwise, Clockwise }
    
    public enum PrimitiveTopology { Triangles, TriangleStrip, Lines, LineStrip, Points }

    public sealed record BlendState
    {
        public static BlendState Opaque { get; } = new();
        public static BlendState AlphaBlend { get; } = new()
        {
            Enabled = true,
            SourceColor = BlendFactor.SourceAlpha,
            DestinationColor = BlendFactor.OneMinusSourceAlpha,
            DestinationAlpha = BlendFactor.OneMinusSourceAlpha
        };

        public bool Enabled { get; init; }
        public BlendFactor SourceColor { get; init; } = BlendFactor.One;
        public BlendFactor DestinationColor { get; init; } = BlendFactor.Zero;
        public BlendOperation ColorOperation { get; init; } = BlendOperation.Add;
        public BlendFactor SourceAlpha { get; init; } = BlendFactor.One;
        public BlendFactor DestinationAlpha { get; init; } = BlendFactor.Zero;
        public BlendOperation AlphaOperation { get; init; } = BlendOperation.Add;
        public ColorWriteMask WriteMask { get; init; } = ColorWriteMask.All;

        internal void Validate()
        {
            if (!Enum.IsDefined(SourceColor) || !Enum.IsDefined(DestinationColor) || !Enum.IsDefined(SourceAlpha) || !Enum.IsDefined(DestinationAlpha) ||
                !Enum.IsDefined(ColorOperation) || !Enum.IsDefined(AlphaOperation) || (WriteMask & ~ColorWriteMask.All) != 0)
                throw new ArgumentOutOfRangeException(nameof(BlendState));
        }
    }
    public sealed record DepthState
    {
        public static DepthState Disabled { get; } = new();
        public static DepthState DepthDisabled => Disabled;
        public static DepthState ReadWrite { get; } = new() { TestEnabled = true, WriteEnabled = true };
        public static DepthState ReadOnly { get; } = new() { TestEnabled = true };

        public bool TestEnabled { get; init; }
        public bool WriteEnabled { get; init; }
        public CompareOperation Compare { get; init; } = CompareOperation.Less;

        internal void Validate()
        {
            if (!Enum.IsDefined(Compare)) throw new ArgumentOutOfRangeException(nameof(Compare));
            if (WriteEnabled && !TestEnabled) throw new ArgumentException("Depth writes require depth testing; use Always for unconditional writes.");
        }
    }
    public sealed record RasterizerState
    {
        public static RasterizerState CullNone { get; } = new();
        public static RasterizerState CullBack { get; } = new() { CullMode = CullMode.Back };

        public CullMode CullMode { get; init; } = CullMode.None;
        public FrontFace FrontFace { get; init; } = FrontFace.CounterClockwise;

        internal void Validate()
        {
            if (!Enum.IsDefined(CullMode) || !Enum.IsDefined(FrontFace)) throw new ArgumentOutOfRangeException(nameof(RasterizerState));
        }
    }
}
