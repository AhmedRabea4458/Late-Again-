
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

        shader.Use();
        Console.WriteLine("Shader compiled and linked successfully!");
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);

        // Clear the screen.
        GL.Clear(ClearBufferMask.ColorBufferBit);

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
