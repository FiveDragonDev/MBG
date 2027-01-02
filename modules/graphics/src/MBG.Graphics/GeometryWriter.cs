using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MBG.Graphics
{
    public readonly ref struct GeometryWriter<TVertex> where TVertex : unmanaged
    {
        public int VertexCount => _vertexCount;
        public int IndexCount => _indexCount;

        private readonly Span<TVertex> _vertices;
        private readonly Span<uint> _indices;
        private readonly uint _baseVertex;

        private readonly ref int _vertexCount;
        private readonly ref int _indexCount;

        public GeometryWriter(Span<TVertex> vertices, Span<uint> indices, ref int vertexCount, ref int indexCount, uint baseVertex = 0)
        {
            _vertices = vertices;
            _indices = indices;

            _baseVertex = baseVertex;

            _vertexCount = ref vertexCount;
            _indexCount = ref indexCount;
        }

        public int AddVertex(in TVertex vertex)
        {
            if (_vertexCount >= _vertices.Length)
                throw new InvalidOperationException("Vertex buffer is full.");

            Unsafe.Add(ref MemoryMarshal.GetReference(_vertices), _vertexCount) = vertex;

            int localIndex = _vertexCount - (int)_baseVertex;
            _vertexCount++;
            return localIndex;
        }

        public void AddTriangle(int a, int b, int c)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)a, (uint)(_vertexCount - (int)_baseVertex));
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)b, (uint)(_vertexCount - (int)_baseVertex));
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)c, (uint)(_vertexCount - (int)_baseVertex));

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