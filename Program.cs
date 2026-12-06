
using System;

using OpenTK.Mathematics;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.Common;
using OpenTK.Graphics.OpenGL4;
using LateAgain.Graphics;

namespace LateAgain;

public class Game : GameWindow
{
    private ShaderProgram? shader;
    private Geometry? triangleGeometry;
    public Game(
        GameWindowSettings gameSettings,
        NativeWindowSettings nativeSettings)
        : base(gameSettings, nativeSettings)
    {
    }

    protected override void OnLoad()
    {
        base.OnLoad();

        // Set the initial viewport using framebuffer dimensions.
        GL.Viewport(
            0,
            0,
            FramebufferSize.X,
            FramebufferSize.Y
        );

        // Set the background color.
        GL.ClearColor(0.12f, 0.08f, 0.18f, 1.0f);

        // Get OpenGL information.
        string version = GL.GetString(StringName.Version);
        string vendor = GL.GetString(StringName.Vendor);
        string renderer = GL.GetString(StringName.Renderer);

        GL.GetInteger(GetPName.MajorVersion, out int major);
        GL.GetInteger(GetPName.MinorVersion, out int minor);

        Console.WriteLine("===== OpenGL Information =====");
        Console.WriteLine($"OpenGL Version: {version}");
        Console.WriteLine($"OpenGL Major: {major}");
        Console.WriteLine($"OpenGL Minor: {minor}");
        Console.WriteLine($"GPU Vendor: {vendor}");
        Console.WriteLine($"GPU Renderer: {renderer}");
        Console.WriteLine("==============================");

        shader = new ShaderProgram(
            "Shaders/vertex.glsl",
            "Shaders/fragment.glsl"
        );

        float[] triangleVertices =
        {
            // Position (x, y)   // Color (r, g, b)
            -0.5f, -0.5f,        1.0f, 0.0f, 0.0f, // Bottom-left: Red
             0.5f, -0.5f,        0.0f, 1.0f, 0.0f, // Bottom-right: Green
             0.0f,  0.5f,        0.0f, 0.0f, 1.0f  // Top: Blue
        };

        int stride = 5 * sizeof(float);
        VertexAttribute[] attributes =
        {
            new VertexAttribute(
                location: 0,
                componentCount: 2,
                type: VertexAttribPointerType.Float,
                normalized: false,
                stride: stride,
                offset: 0),
            new VertexAttribute(
                location: 1,
                componentCount: 3,
                type: VertexAttribPointerType.Float,
                normalized: false,
                stride: stride,
                offset: 2 * sizeof(float))
        };

        triangleGeometry = new Geometry();
        triangleGeometry.UploadData(triangleVertices, vertexCount: 3);
        triangleGeometry.ConfigureAttributes(attributes);

        Console.WriteLine("Shader compiled and linked, and triangle geometry initialized.");
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);

        // Clear the screen.
        GL.Clear(ClearBufferMask.ColorBufferBit);

        // Bind shader and draw the triangle geometry.
        shader?.Use();
        triangleGeometry?.Draw();

        // Display the rendered frame.
        SwapBuffers();
    }

    protected override void OnFramebufferResize(FramebufferResizeEventArgs e)
    {
        base.OnFramebufferResize(e);

        // Update the viewport when framebuffer size changes.
        GL.Viewport(0, 0, e.Width, e.Height);
    }

    protected override void OnUnload()
    {
        triangleGeometry?.Dispose();
        shader?.Dispose();

        base.OnUnload();
    }
}

public static class Program
{
    public static void Main()
    {
        var gameSettings = GameWindowSettings.Default;

        var nativeSettings = new NativeWindowSettings()
        {
            ClientSize = new Vector2i(1000, 600),
            Title = "Late Again! - 2D Classroom Game",
            API = ContextAPI.OpenGL,
            APIVersion = new Version(3, 3),
            Profile = ContextProfile.Core
        };

        using var game = new Game(gameSettings, nativeSettings);

        game.Run();
    }
}
