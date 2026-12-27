using System;
using System.Collections.Generic;
using System.IO;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace LateAgain.Graphics;

public class ShaderProgram : IDisposable
{
    // Uniform locations are resolved once and reused for every later upload.
    private readonly Dictionary<string, int> _uniformLocations = new();

    public int Handle { get; private set; }

    public ShaderProgram(string vertexPath, string fragmentPath)
    {
        string vertexSource = File.ReadAllText(vertexPath);
        string fragmentSource = File.ReadAllText(fragmentPath);

        int vertexShader = 0;
        int fragmentShader = 0;
        int program = 0;

        try
        {
            // Compile Vertex Shader
            vertexShader = CompileShader(
                ShaderType.VertexShader,
                vertexSource
            );

            // Compile Fragment Shader
            fragmentShader = CompileShader(
                ShaderType.FragmentShader,
                fragmentSource
            );

            // Create Shader Program
            program = GL.CreateProgram();

            // Attach shaders
            GL.AttachShader(program, vertexShader);
            GL.AttachShader(program, fragmentShader);

            // Link program
            GL.LinkProgram(program);

            GL.GetProgram(
                program,
                GetProgramParameterName.LinkStatus,
                out int success
            );

            if (success == 0)
            {
                string error = GL.GetProgramInfoLog(program);
                throw new Exception(
                    $"Shader Program Linking Failed:\n{error}"
                );
            }

            Handle = program;
        }
        catch
        {
            if (program != 0)
                GL.DeleteProgram(program);

            throw;
        }
        finally
        {
            if (vertexShader != 0)
                GL.DeleteShader(vertexShader);

            if (fragmentShader != 0)
                GL.DeleteShader(fragmentShader);
        }
    }

    private static int CompileShader(
        ShaderType type,
        string source
    )
    {
        int shader = GL.CreateShader(type);

        GL.ShaderSource(shader, source);
        GL.CompileShader(shader);

        GL.GetShader(
            shader,
            ShaderParameter.CompileStatus,
            out int success
        );

        if (success == 0)
        {
            string error = GL.GetShaderInfoLog(shader);

            GL.DeleteShader(shader);

            throw new Exception(
                $"{type} Compilation Failed:\n{error}"
            );
        }

        return shader;
    }

    public void Use()
    {
        if (Handle == 0)
            throw new ObjectDisposedException(nameof(ShaderProgram));

        GL.UseProgram(Handle);
    }

    public void SetMatrix3(string name, Matrix3 matrix)
    {
        if (Handle == 0)
            throw new ObjectDisposedException(nameof(ShaderProgram));

        int location = GetUniformLocation(name);

        GL.UniformMatrix3(location, transpose: false, ref matrix);
    }

    private int GetUniformLocation(string name)
    {
        if (_uniformLocations.TryGetValue(name, out int location))
            return location;

        location = GL.GetUniformLocation(Handle, name);

        if (location < 0)
            throw new Exception(
                $"Uniform '{name}' was not found in the shader program."
            );

        _uniformLocations[name] = location;
        return location;
    }

    public void Dispose()
    {
        if (Handle != 0)
        {
            GL.DeleteProgram(Handle);
            Handle = 0;
        }

        _uniformLocations.Clear();

        GC.SuppressFinalize(this);
    }
}
