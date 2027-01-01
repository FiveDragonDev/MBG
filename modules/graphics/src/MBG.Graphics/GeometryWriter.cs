using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Graphics
{
    public ref struct GeometryWriter<TVertex> where TVertex : unmanaged
    {
        public readonly int VertexCount => _vertexCount;
        public readonly int IndexCount => _indexCount;

        private readonly Span<TVertex> _vertices;
        private readonly Span<uint> _indices;

        private readonly uint _baseVertex;

        private int _vertexCount;
        private int _indexCount;

        public GeometryWriter(Span<TVertex> vertices, Span<uint> indices, uint baseVertex = 0)
        {
            _vertices = vertices;
            _indices = indices;

            _baseVertex = baseVertex;

            _vertexCount = 0;
            _indexCount = 0;
        }

        public int AddVertex(in TVertex vertex)
        {
            if (_vertexCount >= _vertices.Length)
                throw new InvalidOperationException("Vertex buffer is full.");

            Unsafe.Add(ref MemoryMarshal.GetReference(_vertices), _vertexCount) = vertex;
            return _vertexCount++;
        }

        public void AddTriangle(int a, int b, int c)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)a, (uint)_vertexCount);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)b, (uint)_vertexCount);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)c, (uint)_vertexCount);

            if (_indices.Length - _indexCount < 3)
                throw new InvalidOperationException("Index buffer is full.");

            ref var indexRef = ref MemoryMarshal.GetReference(_indices);

            Unsafe.Add(ref indexRef, _indexCount) = _baseVertex + (uint)a;
            Unsafe.Add(ref indexRef, _indexCount + 1) = _baseVertex + (uint)b;
            Unsafe.Add(ref indexRef, _indexCount + 2) = _baseVertex + (uint)c;

            _indexCount += 3;
        }
    }
}