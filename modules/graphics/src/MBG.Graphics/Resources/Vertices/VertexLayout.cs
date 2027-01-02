using System.Runtime.CompilerServices;

namespace MBG.Graphics.Resources.Vertices
{
    public enum VertexStepRate
    {
        PerVertex = 0,
        PerInstance = 1,
    }

    public sealed class VertexLayout
    {
        public ReadOnlySpan<VertexAttribute> Attributes => _attributes;
        public int InstanceDivisor => (int)StepRate;

        public readonly int StrideInBytes;
        public readonly VertexStepRate StepRate;

        private readonly VertexAttribute[] _attributes;

        public VertexLayout(int strideInBytes, VertexAttribute[] attributes, VertexStepRate stepRate = VertexStepRate.PerVertex)
        {
            ArgumentNullException.ThrowIfNull(attributes);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(attributes.Length);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(strideInBytes);
            if (!Enum.IsDefined(stepRate)) throw new ArgumentOutOfRangeException(nameof(stepRate));

            HashSet<int> locations = [];
            foreach (var attribute in attributes)
            {
                if (!locations.Add(attribute.Location))
                    throw new ArgumentException("Vertex attribute locations must be unique.", nameof(attributes));

                if (attribute.OffsetInBytes > strideInBytes - attribute.Format.GetSizeInBytes())
                    throw new ArgumentException("Vertex attribute extends beyond the stride.", nameof(attributes));
            }

            StrideInBytes = strideInBytes;
            _attributes = [.. attributes];
            StepRate = stepRate;
        }

        public static VertexLayout For<TVertex>(params VertexAttribute[] attributes) where TVertex : unmanaged =>
            new(Unsafe.SizeOf<TVertex>(), attributes, VertexStepRate.PerVertex);

        public static VertexLayout PerInstance<TVertex>(params VertexAttribute[] attributes) where TVertex : unmanaged =>
            new(Unsafe.SizeOf<TVertex>(), attributes, VertexStepRate.PerInstance);
    }
}
