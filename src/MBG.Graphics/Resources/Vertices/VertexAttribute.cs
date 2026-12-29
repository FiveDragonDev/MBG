namespace MBG.Graphics.Resources.Vertices
{
    public enum VertexFormat
    {
        F16, F16x2, F16x3, F16x4,
        F32, F32x2, F32x3, F32x4,
        F64, F64x2, F64x3, F64x4,

        UN8, UN8x2, UN8x4,
        SN8, SN8x2, SN8x4,

        UN16, UN16x2, UN16x4,
        SN16, SN16x2, SN16x4,

        U8, U8x2, U8x4,
        I8, I8x2, I8x4,
        U16, U16x2, U16x4,
        I16, I16x2, I16x4,
        U32, U32x2, U32x3, U32x4,
        I32, I32x2, I32x3, I32x4,

        UN10_10_10_2,
        SN10_10_10_2,
    }

    public static class VertexFormatHelper
    {
        /// <summary>
        /// Size in bits of a single component.<br />
        /// Throws for packed formats where components have unequal sizes
        /// (UN10_10_10_2 / SN10_10_10_2); use <see cref="GetTotalBitSize"/> there instead.
        /// </summary>
        public static int GetComponentBitSize(this VertexFormat format) => format switch
        {
            VertexFormat.SN10_10_10_2 or VertexFormat.UN10_10_10_2 =>
                throw new ArgumentException("Packed formats have unequal component sizes; use GetTotalBitSize instead.", nameof(format)),

            VertexFormat.I8 or VertexFormat.I8x2 or VertexFormat.I8x4 or
            VertexFormat.U8 or VertexFormat.U8x2 or VertexFormat.U8x4 or
            VertexFormat.SN8 or VertexFormat.SN8x2 or VertexFormat.SN8x4 or
            VertexFormat.UN8 or VertexFormat.UN8x2 or VertexFormat.UN8x4 => 8,

            VertexFormat.I16 or VertexFormat.I16x2 or VertexFormat.I16x4 or
            VertexFormat.U16 or VertexFormat.U16x2 or VertexFormat.U16x4 or
            VertexFormat.F16 or VertexFormat.F16x2 or VertexFormat.F16x3 or VertexFormat.F16x4 or
            VertexFormat.SN16 or VertexFormat.SN16x2 or VertexFormat.SN16x4 or
            VertexFormat.UN16 or VertexFormat.UN16x2 or VertexFormat.UN16x4 => 16,

            VertexFormat.I32 or VertexFormat.I32x2 or VertexFormat.I32x3 or VertexFormat.I32x4 or
            VertexFormat.U32 or VertexFormat.U32x2 or VertexFormat.U32x3 or VertexFormat.U32x4 or
            VertexFormat.F32 or VertexFormat.F32x2 or VertexFormat.F32x3 or VertexFormat.F32x4 => 32,

            VertexFormat.F64 or VertexFormat.F64x2 or VertexFormat.F64x3 or VertexFormat.F64x4 => 64,

            _ => throw new ArgumentException("Unknown vertex format.", nameof(format))
        };

        /// <summary>
        /// Number of components in the format (including packed formats, which have 4).
        /// </summary>
        public static int GetComponentCount(this VertexFormat format) => format switch
        {
            VertexFormat.I8 or VertexFormat.U8 or
            VertexFormat.SN8 or VertexFormat.UN8 or
            VertexFormat.I16 or VertexFormat.U16 or VertexFormat.F16 or
            VertexFormat.SN16 or VertexFormat.UN16 or
            VertexFormat.I32 or VertexFormat.U32 or VertexFormat.F32 or
            VertexFormat.F64 => 1,

            VertexFormat.I8x2 or VertexFormat.U8x2 or
            VertexFormat.SN8x2 or VertexFormat.UN8x2 or
            VertexFormat.I16x2 or VertexFormat.U16x2 or VertexFormat.F16x2 or
            VertexFormat.UN16x2 or VertexFormat.SN16x2 or
            VertexFormat.I32x2 or VertexFormat.U32x2 or
            VertexFormat.F32x2 or VertexFormat.F64x2 => 2,

            VertexFormat.F16x3 or
            VertexFormat.I32x3 or VertexFormat.U32x3 or VertexFormat.F32x3 or
            VertexFormat.F64x3 => 3,

            VertexFormat.SN10_10_10_2 or VertexFormat.UN10_10_10_2 or

            VertexFormat.I8x4 or VertexFormat.U8x4 or
            VertexFormat.I16x4 or VertexFormat.U16x4 or VertexFormat.F16x4 or
            VertexFormat.I32x4 or VertexFormat.U32x4 or VertexFormat.F32x4 or
            VertexFormat.SN8x4 or VertexFormat.UN8x4 or
            VertexFormat.SN16x4 or VertexFormat.UN16x4 or
            VertexFormat.F64x4 => 4,

            _ => throw new ArgumentException("Unknown vertex format.", nameof(format))
        };

        /// <summary>
        /// Total size of the format in bits.
        /// </summary>
        public static int GetTotalBitSize(this VertexFormat format) => format switch
        {
            VertexFormat.I8 or VertexFormat.U8 or VertexFormat.SN8 or VertexFormat.UN8 => 8,

            VertexFormat.I16 or VertexFormat.U16 or VertexFormat.F16 or VertexFormat.SN16 or VertexFormat.UN16 or
            VertexFormat.I8x2 or VertexFormat.U8x2 or VertexFormat.SN8x2 or VertexFormat.UN8x2 => 16,

            VertexFormat.I32 or VertexFormat.U32 or VertexFormat.F32 or
            VertexFormat.SN10_10_10_2 or VertexFormat.UN10_10_10_2 or
            VertexFormat.I16x2 or VertexFormat.U16x2 or
            VertexFormat.UN16x2 or VertexFormat.SN16x2 or
            VertexFormat.F16x2 or
            VertexFormat.I8x4 or VertexFormat.U8x4 or VertexFormat.SN8x4 or VertexFormat.UN8x4 => 32,

            VertexFormat.F16x3 => 48,

            VertexFormat.F64 or
            VertexFormat.I32x2 or VertexFormat.U32x2 or
            VertexFormat.F32x2 or
            VertexFormat.I16x4 or VertexFormat.U16x4 or
            VertexFormat.F16x4 or
            VertexFormat.SN16x4 or VertexFormat.UN16x4 => 64,

            VertexFormat.F32x3 or VertexFormat.I32x3 or VertexFormat.U32x3 => 96,

            VertexFormat.F64x2 or
            VertexFormat.I32x4 or VertexFormat.U32x4 or
            VertexFormat.F32x4 => 128,

            VertexFormat.F64x3 => 192,

            VertexFormat.F64x4 => 256,

            _ => throw new ArgumentException("Unknown vertex format.", nameof(format))
        };

        /// <summary>Total size of the format in bytes. All supported formats are byte-aligned.</summary>
        public static int GetSizeInBytes(this VertexFormat format) => format.GetTotalBitSize() >> 3;

        public static bool IsInteger(this VertexFormat format) => format is
            VertexFormat.I8 or VertexFormat.I8x2 or VertexFormat.I8x4 or
            VertexFormat.U8 or VertexFormat.U8x2 or VertexFormat.U8x4 or
            VertexFormat.I16 or VertexFormat.I16x2 or VertexFormat.I16x4 or
            VertexFormat.U16 or VertexFormat.U16x2 or VertexFormat.U16x4 or
            VertexFormat.I32 or VertexFormat.I32x2 or VertexFormat.I32x3 or VertexFormat.I32x4 or
            VertexFormat.U32 or VertexFormat.U32x2 or VertexFormat.U32x3 or VertexFormat.U32x4;

        public static bool IsNormalized(this VertexFormat format) => format is
            VertexFormat.SN8 or VertexFormat.SN8x2 or VertexFormat.SN8x4 or
            VertexFormat.UN8 or VertexFormat.UN8x2 or VertexFormat.UN8x4 or
            VertexFormat.SN16 or VertexFormat.SN16x2 or VertexFormat.SN16x4 or
            VertexFormat.UN16 or VertexFormat.UN16x2 or VertexFormat.UN16x4 or
            VertexFormat.SN10_10_10_2 or VertexFormat.UN10_10_10_2;
    }

    public readonly struct VertexAttribute
    {
        public readonly int Location;
        public readonly int OffsetInBytes;
        public readonly VertexFormat Format;

        public VertexAttribute(int location, int offsetInBytes, VertexFormat format)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(location);
            ArgumentOutOfRangeException.ThrowIfNegative(offsetInBytes);
            if (!Enum.IsDefined(format)) throw new ArgumentException("Unknown vertex format.", nameof(format));

            Location = location;
            OffsetInBytes = offsetInBytes;
            Format = format;
        }
    }
}
