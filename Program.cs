
using System;
using System.Collections.Generic;

using OpenTK.Mathematics;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.Common;
using OpenTK.Graphics.OpenGL4;
using LateAgain.Graphics;
using LateAgain.Scene;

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

    // M2-02: model matrices uploaded to the uModel uniform before each draw.
    private const string ModelMatrixUniformName = "uModel";

    // M2-03 / M2-04: clamp extreme frame-time spikes (e.g. window drag or debugger pause) in seconds.
    public const float MaxDeltaTimeSeconds = 0.1f;

    private readonly List<IUpdatable> updatables = new();
    private bool isPaused;

    private Matrix3 identityMatrix = Matrix3.Identity;
    private Matrix3 translationDemoMatrix = Matrix3.Identity;
    private Matrix3 rotationDemoMatrix = Matrix3.Identity;
    private Matrix3 scaleDemoMatrix = Matrix3.Identity;

    /// <summary>
    /// Gets or sets whether gameplay is paused. When <see langword="true"/>, time-dependent scene updates stop
    /// while rendering continues without mutating state.
    /// </summary>
    public bool IsPaused
    {
        get => isPaused;
        set => isPaused = value;
    }

    /// <summary>
    /// Gets whether time-dependent scene updates are permitted to run on the current frame.
    /// </summary>
    public bool CanUpdate => !isPaused;

    /// <summary>
    /// Gets the most recent clamped frame delta time in seconds measured by <see cref="OnUpdateFrame"/>.
    /// </summary>
    public float LastDeltaTime { get; private set; }

    public Game(
        GameWindowSettings gameSettings,
        NativeWindowSettings nativeSettings)
        : base(gameSettings, nativeSettings)
    {
    }

    /// <summary>
    /// Registers a scene object to receive per-frame <see cref="IUpdatable.Update"/> calls while <see cref="CanUpdate"/> is true.
    /// </summary>
    /// <param name="updatable">The updatable object to register.</param>
    public void RegisterUpdatable(IUpdatable updatable)
    {
        ArgumentNullException.ThrowIfNull(updatable);

        if (!updatables.Contains(updatable))
        {
            updatables.Add(updatable);
        }
    }

    /// <summary>
    /// Removes a previously registered scene object from the update loop.
    /// </summary>
    /// <param name="updatable">The updatable object to remove.</param>
    /// <returns><see langword="true"/> if the object was found and removed; otherwise, <see langword="false"/>.</returns>
    public bool UnregisterUpdatable(IUpdatable updatable)
    {
        ArgumentNullException.ThrowIfNull(updatable);
        return updatables.Remove(updatable);
    }

    /// <summary>
    /// Converts OpenTK's elapsed frame time in seconds to single-precision seconds and clamps extreme spikes.
    /// </summary>
    /// <param name="elapsedSeconds">Elapsed time in seconds from <see cref="FrameEventArgs.Time"/>.</param>
    /// <returns>A safe delta time in seconds within <c>[0, MaxDeltaTimeSeconds]</c>.</returns>
    private static float ComputeDeltaTimeSeconds(double elapsedSeconds)
    {
        if (!double.IsFinite(elapsedSeconds) || elapsedSeconds <= 0.0)
        {
            return 0f;
        }

        return MathF.Min((float)elapsedSeconds, MaxDeltaTimeSeconds);
    }

    private void UpdateScene(float deltaTime)
    {
        if (!CanUpdate || deltaTime <= 0f)
        {
            return;
        }

        for (int i = 0; i < updatables.Count; i++)
        {
            updatables[i].Update(deltaTime);
        }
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

        // M2-02: model matrices for the shader integration.
        identityMatrix = Matrix3.Identity;

        // Translation demo: the purple filled circle moves down-right by (0.25, -0.30).
        translationDemoMatrix = Transform2D.Translation(0.25f, -0.30f);

        // Rotation demo: the rectangle outline turns 15 degrees counter-clockwise around its center.
        rotationDemoMatrix = Transform2D.Around(
            new Vector2(-0.50f, -0.50f),
            Transform2D.Rotation(MathF.PI / 12f)
        );

        // Scale demo: the yellow outlined circle grows 1.7x around its own center.
        scaleDemoMatrix = Transform2D.Around(
            new Vector2(-0.55f, -0.50f),
            Transform2D.Scale(1.7f)
        );

        // Resolve (and cache) uModel now so a missing uniform fails fast at load time.
        // The program must be current before any uniform upload, or GL raises INVALID_OPERATION.
        shader?.Use();
        shader?.SetMatrix3(ModelMatrixUniformName, identityMatrix);

        Console.WriteLine("Shader compiled and linked, and primitive test geometries initialized.");
        Console.WriteLine($"Uniform '{ModelMatrixUniformName}' resolved and ready for uploads.");
    }

    protected override void OnUpdateFrame(FrameEventArgs args)
    {
        base.OnUpdateFrame(args);

        // OpenTK's FrameEventArgs.Time reports elapsed time since the last update in seconds.
        float deltaTime = ComputeDeltaTimeSeconds(args.Time);
        LastDeltaTime = deltaTime;

        UpdateScene(deltaTime);
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);

        // Clear the screen.
        GL.Clear(ClearBufferMask.ColorBufferBit);

        // Bind shader and draw all four primitive geometries.
        // A model matrix is uploaded before every draw; unchanged geometry uses identity.
        shader?.Use();

        shader?.SetMatrix3(ModelMatrixUniformName, identityMatrix);
        trianglesGeometry?.Draw(PrimitiveType.Triangles);
        linesGeometry?.Draw(PrimitiveType.Lines);

        // Rotation demo: rectangle outline rotated 15 degrees around its center.
        shader?.SetMatrix3(ModelMatrixUniformName, rotationDemoMatrix);
        lineLoopGeometry?.Draw(PrimitiveType.LineLoop);

        shader?.SetMatrix3(ModelMatrixUniformName, identityMatrix);
        triangleFanGeometry?.Draw(PrimitiveType.TriangleFan);
        ellipseGeometry?.Draw(PrimitiveType.Points);
        horizontalLineGeometry?.Draw(PrimitiveType.Lines);
        verticalLineGeometry?.Draw(PrimitiveType.Lines);
        diagonalLineGeometry?.Draw(PrimitiveType.Lines);
        filledCircleGeometry?.Draw(Primitives2D.GetCirclePrimitiveType(filled: true));
        outlinedCircleGeometry?.Draw(Primitives2D.GetCirclePrimitiveType(filled: false));

        // Scale demo: yellow outlined circle scaled 1.7x around its own center.
        shader?.SetMatrix3(ModelMatrixUniformName, scaleDemoMatrix);
        lowSegmentCircleGeometry?.Draw(Primitives2D.GetCirclePrimitiveType(filled: false));

        // Translation demo: purple filled circle shifted down-right.
        shader?.SetMatrix3(ModelMatrixUniformName, translationDemoMatrix);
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
        updatables.Clear();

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
