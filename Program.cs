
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
    private Geometry? trianglesGeometry;
    private Geometry? linesGeometry;
    private Geometry? lineLoopGeometry;
    private Geometry? triangleFanGeometry;
    private Geometry? ellipseGeometry;
    private Geometry? horizontalLineGeometry;
    private Geometry? verticalLineGeometry;
    private Geometry? diagonalLineGeometry;
    private Geometry? filledCircleGeometry;
    private Geometry? outlinedCircleGeometry;
    private Geometry? lowSegmentCircleGeometry;
    private Geometry? highSegmentCircleGeometry;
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

        var attributes = PositionColorLayout.Attributes;

        // Top-left quadrant: two independent triangles (6 vertices).
        float[] trianglesVertices =
        {
            // Position (x, y)   // Color (r, g, b)
            -0.85f,  0.25f,      1.0f, 0.2f, 0.2f,
            -0.55f,  0.25f,      1.0f, 0.8f, 0.2f,
            -0.70f,  0.75f,      1.0f, 0.5f, 0.2f,

            -0.45f,  0.25f,      0.2f, 0.8f, 1.0f,
            -0.15f,  0.25f,      0.2f, 0.4f, 1.0f,
            -0.30f,  0.75f,      0.6f, 0.9f, 1.0f
        };
        trianglesGeometry = new Geometry(trianglesVertices, vertexCount: 6, attributes);

        // Top-right quadrant: two independent line segments (4 vertices).
        float[] linesVertices =
        {
            // Position (x, y)   // Color (r, g, b)
             0.20f,  0.70f,      1.0f, 1.0f, 0.2f,
             0.80f,  0.70f,      1.0f, 0.4f, 0.2f,

             0.20f,  0.35f,      0.2f, 1.0f, 0.6f,
             0.80f,  0.35f,      0.2f, 0.8f, 1.0f
        };
        linesGeometry = new Geometry(linesVertices, vertexCount: 4, attributes);

        // Bottom-left quadrant: closed rectangle outline using LineLoop (4 vertices).
        float[] lineLoopVertices =
        {
            // Position (x, y)   // Color (r, g, b)
            -0.80f, -0.20f,      1.0f, 0.3f, 0.8f,
            -0.20f, -0.20f,      0.3f, 1.0f, 0.9f,
            -0.20f, -0.80f,      0.3f, 0.6f, 1.0f,
            -0.80f, -0.80f,      1.0f, 0.9f, 0.3f
        };
        lineLoopGeometry = new Geometry(lineLoopVertices, vertexCount: 4, attributes);

        // Bottom-right quadrant: filled fan shape using TriangleFan (1 center + 4 outer vertices).
        float[] triangleFanVertices =
        {
            // Position (x, y)   // Color (r, g, b)
             0.50f, -0.75f,      1.0f, 1.0f, 1.0f, // Center
             0.18f, -0.55f,      1.0f, 0.2f, 0.2f,
             0.35f, -0.20f,      0.2f, 1.0f, 0.2f,
             0.65f, -0.20f,      0.2f, 0.4f, 1.0f,
             0.82f, -0.55f,      1.0f, 0.3f, 0.9f
        };
        triangleFanGeometry = new Geometry(triangleFanVertices, vertexCount: 5, attributes);
        float[] ellipseVertices = Primitives2D.GenerateEllipseVertices(
    center: new Vector2(0f, 0f),
    radiusX: 180,
    radiusY: 100,
    color: new Vector3(1f, 0.8f, 0.2f),
    viewportWidth: FramebufferSize.X,
    viewportHeight: FramebufferSize.Y
);

ellipseGeometry = new Geometry(
    ellipseVertices,
    PositionColorLayout.GetVertexCount(ellipseVertices),
    attributes
);

        // Reusable line geometry tests: horizontal (red), vertical (green), diagonal (blue).
        horizontalLineGeometry = Primitives2D.CreateLine(
            startPosition: new Vector2(-0.8f, 0.0f),
            endPosition: new Vector2(0.8f, 0.0f),
            color: new Vector3(1.0f, 0.0f, 0.0f)
        );
        verticalLineGeometry = Primitives2D.CreateLine(
            startPosition: new Vector2(0.0f, -0.8f),
            endPosition: new Vector2(0.0f, 0.8f),
            color: new Vector3(0.0f, 1.0f, 0.0f)
        );
        diagonalLineGeometry = Primitives2D.CreateLine(
            startPosition: new Vector2(-0.7f, -0.7f),
            endPosition: new Vector2(0.7f, 0.7f),
            color: new Vector3(0.0f, 0.0f, 1.0f)
        );

        // Reusable circle geometry tests: filled/outlined, varied centers, radii, colors, and segment counts.
        filledCircleGeometry = Primitives2D.CreateCircle(
            center: new Vector2(-0.55f, 0.50f),
            radius: 0.18f,
            color: new Vector3(0.95f, 0.35f, 0.25f),
            segments: 36,
            filled: true
        );
        outlinedCircleGeometry = Primitives2D.CreateCircle(
            center: new Vector2(0.55f, 0.50f),
            radius: 0.22f,
            color: new Vector3(0.25f, 0.90f, 0.85f),
            segments: 24,
            filled: false
        );
        lowSegmentCircleGeometry = Primitives2D.CreateCircle(
            center: new Vector2(-0.55f, -0.50f),
            radius: 0.14f,
            color: new Vector3(1.0f, 0.85f, 0.20f),
            segments: 12,
            filled: false
        );
        highSegmentCircleGeometry = Primitives2D.CreateCircle(
            center: new Vector2(0.55f, -0.50f),
            radius: 0.15f,
            color: new Vector3(0.55f, 0.35f, 0.95f),
            segments: 48,
            filled: true
        );

        Console.WriteLine("Shader compiled and linked, and primitive test geometries initialized.");
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);

        // Clear the screen.
        GL.Clear(ClearBufferMask.ColorBufferBit);

        // Bind shader and draw all four primitive geometries.
        shader?.Use();
        trianglesGeometry?.Draw(PrimitiveType.Triangles);
        linesGeometry?.Draw(PrimitiveType.Lines);
        lineLoopGeometry?.Draw(PrimitiveType.LineLoop);
        triangleFanGeometry?.Draw(PrimitiveType.TriangleFan);
        ellipseGeometry?.Draw(PrimitiveType.Points);
        horizontalLineGeometry?.Draw(PrimitiveType.Lines);
        verticalLineGeometry?.Draw(PrimitiveType.Lines);
        diagonalLineGeometry?.Draw(PrimitiveType.Lines);
        filledCircleGeometry?.Draw(Primitives2D.GetCirclePrimitiveType(filled: true));
        outlinedCircleGeometry?.Draw(Primitives2D.GetCirclePrimitiveType(filled: false));
        lowSegmentCircleGeometry?.Draw(Primitives2D.GetCirclePrimitiveType(filled: false));
        highSegmentCircleGeometry?.Draw(Primitives2D.GetCirclePrimitiveType(filled: true));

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
        trianglesGeometry?.Dispose();
        linesGeometry?.Dispose();
        lineLoopGeometry?.Dispose();
        triangleFanGeometry?.Dispose();
        shader?.Dispose();
        ellipseGeometry?.Dispose();
        horizontalLineGeometry?.Dispose();
        verticalLineGeometry?.Dispose();
        diagonalLineGeometry?.Dispose();
        filledCircleGeometry?.Dispose();
        outlinedCircleGeometry?.Dispose();
        lowSegmentCircleGeometry?.Dispose();
        highSegmentCircleGeometry?.Dispose();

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
