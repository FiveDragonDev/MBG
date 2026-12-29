using System.Runtime.CompilerServices;

namespace MBG.Graphics.Resources.Vertices
{
    public sealed class VertexLayout
    {
        public ReadOnlySpan<VertexAttribute> Attributes => _attributes;
        public readonly int StrideInBytes;
        public readonly int InstanceDivisor; // 0 = per-vertex, 1 = per-instance, etc.

        private readonly VertexAttribute[] _attributes;

        public VertexLayout(int strideInBytes, VertexAttribute[] attributes, int instanceDivisor = 0)
        {
            ArgumentNullException.ThrowIfNull(attributes);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(attributes.Length);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(strideInBytes);
            ArgumentOutOfRangeException.ThrowIfNegative(instanceDivisor);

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
            InstanceDivisor = instanceDivisor;
        }

        public static VertexLayout For<TVertex>(params VertexAttribute[] attributes)
            where TVertex : unmanaged => new(Unsafe.SizeOf<TVertex>(), attributes, 0);

        public static VertexLayout For<TVertex>(int instanceDivisor, params VertexAttribute[] attributes)
            where TVertex : unmanaged => new(Unsafe.SizeOf<TVertex>(), attributes, instanceDivisor);
    }
}
