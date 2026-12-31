using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Backend.OpenGL.Devices;
using OpenTK.Graphics.OpenGL4;

namespace MBG.Graphics.Backend.OpenGL.Resources
{
    internal sealed class GLShaderProgramBackend : IShaderProgramBackend
    {
        private readonly int _handle;

        private readonly GLGraphicsDevice _device;

        private GLShaderProgramBackend(GLGraphicsDevice device, int handle) => (_device, _handle) = (device, handle);

        public static GLShaderProgramBackend Create(GLGraphicsDevice device, string vertexShaderSource, string fragmentShaderSource)
        {
            device.MakeCurrent();
            int vs = CompileShader(ShaderType.VertexShader, vertexShaderSource);
            int fs = 0, handle = 0;

            try
            {
                fs = CompileShader(ShaderType.FragmentShader, fragmentShaderSource);
                handle = GL.CreateProgram();

                GL.AttachShader(handle, vs);
                GL.AttachShader(handle, fs);
                GL.LinkProgram(handle);
                
                GL.GetProgram(handle, GetProgramParameterName.LinkStatus, out int ok);
                if (ok == 0) throw new InvalidOperationException("Link error: " + GL.GetProgramInfoLog(handle));

                GL.DetachShader(handle, vs);
                GL.DetachShader(handle, fs);
                
                return new(device, handle);
            }
            catch
            {
                if (handle != 0) GL.DeleteProgram(handle);
                throw;
            }
            finally
            {
                GL.DeleteShader(vs);
                if (fs != 0) GL.DeleteShader(fs);
            }
        }

        public void Use() => _device.UseProgram(_handle);

        public void SetTextureSlot(string name, int slot)
        {
            if ((uint)slot >= (uint)_device.MaxTextureSlots)
                throw new ArgumentOutOfRangeException(nameof(slot), "Texture slot exceeds the device limit.");
            _device.MakeCurrent();
            int location = GL.GetUniformLocation(_handle, name);
            if (location < 0) throw new ArgumentException("Shader input was not found or is inactive.", nameof(name));
            Use();
            GL.Uniform1(location, slot);
        }

        private static int CompileShader(ShaderType type, string src)
        {
            int shader = GL.CreateShader(type);

            GL.ShaderSource(shader, src);

            GL.CompileShader(shader);

            GL.GetShader(shader, ShaderParameter.CompileStatus, out int ok);
            if (ok == 0)
            {
                string log = GL.GetShaderInfoLog(shader);
                GL.DeleteShader(shader);
                throw new InvalidOperationException($"{type} compile error: " + log);
            }

            return shader;
        }

        public void Dispose() => _device.DeleteProgram(_handle);
    }
}
