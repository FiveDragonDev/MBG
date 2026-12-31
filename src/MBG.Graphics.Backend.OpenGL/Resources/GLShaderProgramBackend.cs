using MBG.Graphics.Resources.Shaders;
using MBG.Graphics.Backend.OpenGL.Devices;
using OpenTK.Graphics.OpenGL4;
using MBG.Graphics.Pipelines;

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

        internal GLBindingLayout Resolve(PipelineLayout layout)
        {
            _device.MakeCurrent();
            GL.GetProgram(_handle, GetProgramParameterName.ActiveUniforms, out int count);
            List<GLTextureInput> inputs = [];
            for (int i = 0; i < count; i++)
            {
                string name = GL.GetActiveUniform(_handle, i, out int size, out ActiveUniformType type);
                if (!type.ToString().Contains("Sampler", StringComparison.Ordinal)) continue;
                inputs.Add(new(name, GL.GetUniformLocation(_handle, name),
                    type == ActiveUniformType.Sampler2D && size == 1 && !name.Contains('[')));
            }
            return new(layout, inputs, _device.MaxTextureSlots);
        }

        internal void Use(GLBindingLayout layout)
        {
            Use();
            // Uniform values belong to the program. Reapply the complete mapping for every draw,
            // including A -> B -> A pipelines sharing this program. No global pipeline cache.
            layout.Apply(SetUniform);
        }

        private static void SetUniform(int location, int slot) => GL.Uniform1(location, slot);

        private static int CompileShader(ShaderType type, string src)
        {
            int shader = GL.CreateShader(type);
            try
            {
                GL.ShaderSource(shader, src);
                GL.CompileShader(shader);
                GL.GetShader(shader, ShaderParameter.CompileStatus, out int ok);
                if (ok == 0) throw new InvalidOperationException($"{type} compile error: " + GL.GetShaderInfoLog(shader));
                return shader;
            }
            catch
            {
                GL.DeleteShader(shader);
                throw;
            }
        }

        public void Dispose() => _device.DeleteProgram(_handle);
    }
}
