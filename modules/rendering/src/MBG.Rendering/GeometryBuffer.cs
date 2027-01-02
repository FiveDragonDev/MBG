using MBG.Graphics;
using MBG.Graphics.Commands;
using MBG.Graphics.Devices;
using MBG.Graphics.Resources.Buffers;
using System.Buffers;
using System.Runtime.CompilerServices;

namespace MBG.Rendering
{
    public sealed class GeometryBuffer<T> : IDisposable
        where T : unmanaged
    {
        public GeometryWriter<T> Writer
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new(_vertices, _indices, ref _verticesCount, ref _indicesCount, _lastBase);
        }

        public Buffer<T> VertexBuffer => _vbo;
        public Buffer<uint> IndexBuffer => _ebo;

        public Span<T> Vertices => _vertices.AsSpan(0, _verticesCount);
        public Span<uint> Indices => _indices.AsSpan(0, _indicesCount);

        public int VerticesCapacity => _verticesCapacity;
        public int IndicesCapacity => _indicesCapacity;

        public int VerticesCount => _verticesCount;
        public int IndicesCount => _indicesCount;

        private T[] _vertices;
        private uint[] _indices;

        private int _verticesCapacity;
        private int _indicesCapacity;

        private int _verticesCount;
        private int _indicesCount;

        private uint _lastBase;

        private readonly Buffer<T> _vbo;
        private readonly Buffer<uint> _ebo;

        private bool _disposed;

        public GeometryBuffer(GraphicsDevice device, int verticesCapacity, int indicesCapacity)
        {
            ArgumentNullException.ThrowIfNull(device);

            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(verticesCapacity);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(indicesCapacity);

            _verticesCapacity = verticesCapacity;
            _indicesCapacity = indicesCapacity;

            _vertices = ArrayPool<T>.Shared.Rent(verticesCapacity);
            _indices = ArrayPool<uint>.Shared.Rent(indicesCapacity);

            _vbo = device.CreateBuffer(BufferUsage.Vertex, _vertices.AsSpan(0, verticesCapacity), BufferUpdateHint.Streaming);
            _ebo = device.CreateBuffer(BufferUsage.Index, _indices.AsSpan(0, indicesCapacity), BufferUpdateHint.Streaming);
        }

        public void Reset()
        {
            ThrowIfDisposed();

            _verticesCount = 0;
            _indicesCount = 0;
            _lastBase = 0;
        }

        public void Upload()
        {
            ThrowIfDisposed();

            _lastBase = (uint)_verticesCount;

            _vbo.Update(Vertices);
            _ebo.Update(Indices);
        }

        /*public void Upload(CommandEncoder encoder)
        {
            ThrowIfDisposed();

            _lastBase = (uint)_verticesCount;

            encoder.UpdateBuffer(_vbo, Vertices);
            encoder.UpdateBuffer(_ebo, Indices);
        }*/

        public void EnsureCapacity(int vertices, int indices)
        {
            ThrowIfDisposed();

            ArgumentOutOfRangeException.ThrowIfNegative(vertices);
            ArgumentOutOfRangeException.ThrowIfNegative(indices);

            int requiredVertices = checked(_verticesCount + vertices);
            int requiredIndices = checked(_indicesCount + indices);

            if (requiredVertices <= _verticesCapacity && requiredIndices <= _indicesCapacity) return;

            Realloc(
                GrowCapacity(_verticesCapacity, requiredVertices),
                GrowCapacity(_indicesCapacity, requiredIndices));
        }

        public void Reserve(int vertices, int indices)
        {
            ThrowIfDisposed();

            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(vertices);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(indices);

            if (vertices <= _verticesCapacity && indices <= _indicesCapacity) return;

            Realloc(
                Math.Max(vertices, _verticesCapacity),
                Math.Max(indices, _indicesCapacity));
        }

        public void Realloc(int verticesCapacity, int indicesCapacity, BufferResizeMode mode = BufferResizeMode.Preserve)
        {
            ThrowIfDisposed();

            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(verticesCapacity);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(indicesCapacity);

            if (mode == BufferResizeMode.Preserve)
            {
                ArgumentOutOfRangeException.ThrowIfLessThan(verticesCapacity, _verticesCount);
                ArgumentOutOfRangeException.ThrowIfLessThan(indicesCapacity, _indicesCount);
            }

            if (verticesCapacity == _verticesCapacity && indicesCapacity == _indicesCapacity) return;

            T[] newVertices = _vertices;
            uint[] newIndices = _indices;

            bool resizeVertices = verticesCapacity != _verticesCapacity;
            bool resizeIndices = indicesCapacity != _indicesCapacity;

            try
            {
                if (resizeVertices)
                {
                    newVertices = ArrayPool<T>.Shared.Rent(verticesCapacity);

                    if (mode == BufferResizeMode.Preserve)
                        Array.Copy(_vertices, newVertices, _verticesCount);
                }

                if (resizeIndices)
                {
                    newIndices = ArrayPool<uint>.Shared.Rent(indicesCapacity);

                    if (mode == BufferResizeMode.Preserve)
                        Array.Copy(_indices, newIndices, _indicesCount);
                }

                if (resizeVertices) _vbo.Resize(verticesCapacity, mode);
                if (resizeIndices) _ebo.Resize(indicesCapacity, mode);
            }
            catch
            {
                if (resizeVertices && newVertices != _vertices)
                    ArrayPool<T>.Shared.Return(newVertices);

                if (resizeIndices && newIndices != _indices)
                    ArrayPool<uint>.Shared.Return(newIndices);

                throw;
            }

            if (resizeVertices)
            {
                ArrayPool<T>.Shared.Return(_vertices);
                _vertices = newVertices;
                _verticesCapacity = verticesCapacity;
            }

            if (resizeIndices)
            {
                ArrayPool<uint>.Shared.Return(_indices);
                _indices = newIndices;
                _indicesCapacity = indicesCapacity;
            }

            if (mode == BufferResizeMode.Discard) Reset();
        }

        private static int GrowCapacity(int current, int required)
        {
            int capacity = current;

            while (capacity < required)
                capacity = capacity <= int.MaxValue >> 1 ?
                    capacity << 1 : required;

            return capacity;
        }

        public void Dispose()
        {
            if (_disposed) return;

            _disposed = true;

            _ebo.Dispose();
            _vbo.Dispose();

            ArrayPool<uint>.Shared.Return(_indices);
            ArrayPool<T>.Shared.Return(_vertices);
        }

        private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
