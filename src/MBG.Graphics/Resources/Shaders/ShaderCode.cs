using System.Text;

namespace MBG.Graphics.Resources.Shaders
{
    public enum ShaderCodeFormat { Glsl, Hlsl, SpirV, Dxil }

    public sealed class ShaderCode
    {
        // A copy prevents MemoryMarshal.TryGetArray from exposing mutable snapshot storage.
        public ReadOnlyMemory<byte> Data => _data.ToArray();
        
        public ShaderCodeFormat Format { get; }
        public string EntryPoint { get; }

        private readonly byte[] _data;

        public ShaderCode(ShaderCodeFormat format, ReadOnlySpan<byte> data, string entryPoint = "main")
        {
            if (!Enum.IsDefined(format)) throw new ArgumentOutOfRangeException(nameof(format));

            if (data.IsEmpty) throw new ArgumentException("Shader code cannot be empty.", nameof(data));
            ArgumentException.ThrowIfNullOrWhiteSpace(entryPoint);
            
            Format = format;
            EntryPoint = entryPoint;
            
            _data = [.. data];
        }

        public static ShaderCode FromSource(ShaderCodeFormat format, string source, string entryPoint = "main")
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(source);
            if (format is not (ShaderCodeFormat.Glsl or ShaderCodeFormat.Hlsl))
                throw new ArgumentException("This format requires binary code.", nameof(format));

            return new(format, Encoding.UTF8.GetBytes(source), entryPoint);
        }
    }
}
