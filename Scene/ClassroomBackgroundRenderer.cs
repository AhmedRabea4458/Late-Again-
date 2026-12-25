using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using LateAgain.Graphics;

namespace LateAgain.Scene;

/// <summary>
/// Renders the static classroom architecture: walls, planked floor, baseboard, entrance door,
/// blackboard with chalk details, and window frame (M3-02).
/// </summary>
public sealed class ClassroomBackgroundRenderer : IDisposable
{
    private readonly Geometry _backdropFillGeometry;
    private readonly Geometry _backdropLineGeometry;
    private readonly Geometry _doorknobGeometry;
    private readonly Geometry _windowOverlayFillGeometry;
    private readonly Geometry _windowOverlayLineGeometry;
    private bool _disposed;

    public bool IsDisposed => _disposed;

    public ClassroomBackgroundRenderer()
    {
        try
        {
        var fills = new List<float>(512);
        var lines = new List<float>(256);

        float wallBottom = ClassroomLayout.FloorTopY;

        // Upper wall with subtle warm lighting gradient.
        SceneMeshBuilder.AppendQuad(
            fills,
            -1.00f, wallBottom, 1.00f, 1.00f,
            bottomColor: new Vector3(0.84f, 0.82f, 0.75f),
            topColor: new Vector3(0.92f, 0.90f, 0.84f));

        // Upper ceiling molding strip.
        SceneMeshBuilder.AppendQuad(
            fills,
            -1.00f, 0.96f, 1.00f, 1.00f,
            new Vector3(0.68f, 0.64f, 0.57f));

        // Classroom wooden floor with subtle front-to-back depth shading.
        SceneMeshBuilder.AppendQuad(
            fills,
            -1.00f, -1.00f, 1.00f, wallBottom,
            bottomColor: new Vector3(0.46f, 0.33f, 0.22f),
            topColor: new Vector3(0.58f, 0.43f, 0.29f));

        // Baseboard separating wall and floor.
        SceneMeshBuilder.AppendQuad(
            fills,
            -1.00f, wallBottom - 0.015f, 1.00f, wallBottom + 0.025f,
            new Vector3(0.36f, 0.25f, 0.17f));

        // Subtle teacher-zone floor mat near the blackboard.
        AxisAlignedBox teacherZone = ClassroomLayout.TeacherAreaBounds;
        SceneMeshBuilder.AppendQuad(
            fills,
            teacherZone.Min.X + 0.06f, teacherZone.Min.Y + 0.02f,
            teacherZone.Max.X - 0.24f, teacherZone.Max.Y - 0.03f,
            new Vector3(0.38f, 0.44f, 0.47f));

        // Entrance door on the back-left wall.
        AxisAlignedBox door = ClassroomLayout.DoorBounds;
        SceneMeshBuilder.AppendQuad(
            fills,
            door.Min.X - 0.015f, door.Min.Y, door.Max.X + 0.015f, door.Max.Y + 0.018f,
            new Vector3(0.30f, 0.20f, 0.13f));
        SceneMeshBuilder.AppendQuad(
            fills,
            door.Min.X, door.Min.Y, door.Max.X, door.Max.Y,
            bottomColor: new Vector3(0.49f, 0.33f, 0.20f),
            topColor: new Vector3(0.56f, 0.39f, 0.24f));
        // Small glass window inset on the classroom door.
        SceneMeshBuilder.AppendQuad(
            fills,
            door.Min.X + 0.035f, door.Max.Y - 0.16f, door.Max.X - 0.035f, door.Max.Y - 0.05f,
            bottomColor: new Vector3(0.58f, 0.75f, 0.86f),
            topColor: new Vector3(0.74f, 0.87f, 0.94f));

        // Window sky backdrop (animated cloud renders on top of this, followed by the window mullions).
        AxisAlignedBox window = ClassroomLayout.WindowBounds;
        SceneMeshBuilder.AppendQuad(
            fills,
            window.Min.X, window.Min.Y, window.Max.X, window.Max.Y,
            bottomColor: new Vector3(0.62f, 0.83f, 0.96f),
            topColor: new Vector3(0.44f, 0.72f, 0.94f));

        // Blackboard wooden frame, slate surface, and chalk tray.
        AxisAlignedBox board = ClassroomLayout.BlackboardBounds;
        SceneMeshBuilder.AppendQuad(
            fills,
            board.Min.X - 0.022f, board.Min.Y - 0.025f, board.Max.X + 0.022f, board.Max.Y + 0.025f,
            new Vector3(0.42f, 0.28f, 0.16f));
        SceneMeshBuilder.AppendQuad(
            fills,
            board.Min.X, board.Min.Y, board.Max.X, board.Max.Y,
            bottomColor: new Vector3(0.11f, 0.26f, 0.19f),
            topColor: new Vector3(0.15f, 0.33f, 0.24f));
        SceneMeshBuilder.AppendQuad(
            fills,
            board.Min.X - 0.030f, board.Min.Y - 0.032f, board.Max.X + 0.030f, board.Min.Y - 0.012f,
            new Vector3(0.34f, 0.22f, 0.12f));

        // Pieces of colored chalk resting on the tray.
        SceneMeshBuilder.AppendQuad(
            fills,
            board.Min.X + 0.08f, board.Min.Y - 0.012f, board.Min.X + 0.12f, board.Min.Y - 0.002f,
            new Vector3(0.95f, 0.95f, 0.92f));
        SceneMeshBuilder.AppendQuad(
            fills,
            board.Min.X + 0.15f, board.Min.Y - 0.012f, board.Min.X + 0.19f, board.Min.Y - 0.002f,
            new Vector3(0.96f, 0.84f, 0.36f));

        // Horizontal wooden floorboard lines across the floor.
        Vector3 plankLineColor = new(0.39f, 0.27f, 0.18f);
        for (float y = -0.88f; y < wallBottom - 0.04f; y += 0.16f)
        {
            SceneMeshBuilder.AppendLine(lines, new Vector2(-1.00f, y), new Vector2(1.00f, y), plankLineColor);
        }

        // Playable-area subtle perimeter guide line on the floor.
        AxisAlignedBox playable = ClassroomLayout.PlayableBounds;
        SceneMeshBuilder.AppendRectOutline(
            lines,
            playable.Min.X, playable.Min.Y, playable.Max.X, playable.Max.Y,
            new Vector3(0.44f, 0.31f, 0.21f));

        // Chalk geometry sketch on the blackboard (axes + triangle).
        Vector3 chalkWhite = new(0.86f, 0.91f, 0.88f);
        Vector3 chalkYellow = new(0.95f, 0.88f, 0.48f);
        SceneMeshBuilder.AppendLine(lines, new Vector2(-0.20f, 0.56f), new Vector2(0.05f, 0.56f), chalkWhite);
        SceneMeshBuilder.AppendLine(lines, new Vector2(-0.20f, 0.56f), new Vector2(-0.20f, 0.80f), chalkWhite);
        SceneMeshBuilder.AppendLine(lines, new Vector2(-0.16f, 0.60f), new Vector2(0.01f, 0.62f), chalkYellow);
        SceneMeshBuilder.AppendLine(lines, new Vector2(0.01f, 0.62f), new Vector2(-0.08f, 0.77f), chalkYellow);
        SceneMeshBuilder.AppendLine(lines, new Vector2(-0.08f, 0.77f), new Vector2(-0.16f, 0.60f), chalkYellow);

        // Chalk "lecture notes" horizontal lines on right half of blackboard.
        for (int row = 0; row < 4; row++)
        {
            float lineY = 0.78f - (row * 0.055f);
            float lineEnd = row == 3 ? 0.28f : 0.37f;
            SceneMeshBuilder.AppendLine(lines, new Vector2(0.12f, lineY), new Vector2(lineEnd, lineY), chalkWhite);
        }

        _backdropFillGeometry = SceneMeshBuilder.CreateGeometry(fills);
        _backdropLineGeometry = SceneMeshBuilder.CreateGeometry(lines);

        _doorknobGeometry = Primitives2D.CreateCircle(
            center: Vector2.Zero,
            radius: 0.012f,
            color: new Vector3(0.90f, 0.76f, 0.32f),
            segments: 14,
            filled: true);

        // Window frame & mullions drawn after the window cloud so the cloud stays behind the panes.
        var windowOverlayFills = new List<float>(128);
        var windowOverlayLines = new List<float>(64);
        Vector3 frameColor = new(0.94f, 0.93f, 0.89f);
        float border = 0.014f;

        // Top, bottom, left, right outer frame bars + center cross mullions.
        SceneMeshBuilder.AppendQuad(windowOverlayFills, window.Min.X - border, window.Max.Y, window.Max.X + border, window.Max.Y + border, frameColor);
        SceneMeshBuilder.AppendQuad(windowOverlayFills, window.Min.X - 0.02f, window.Min.Y - 0.018f, window.Max.X + 0.02f, window.Min.Y, new Vector3(0.78f, 0.75f, 0.69f));
        SceneMeshBuilder.AppendQuad(windowOverlayFills, window.Min.X - border, window.Min.Y, window.Min.X, window.Max.Y, frameColor);
        SceneMeshBuilder.AppendQuad(windowOverlayFills, window.Max.X, window.Min.Y, window.Max.X + border, window.Max.Y, frameColor);

        float midX = window.Center.X;
        float midY = window.Center.Y;
        SceneMeshBuilder.AppendQuad(windowOverlayFills, midX - 0.005f, window.Min.Y, midX + 0.005f, window.Max.Y, frameColor);
        SceneMeshBuilder.AppendQuad(windowOverlayFills, window.Min.X, midY - 0.006f, window.Max.X, midY + 0.006f, frameColor);

        SceneMeshBuilder.AppendRectOutline(
            windowOverlayLines,
            window.Min.X, window.Min.Y, window.Max.X, window.Max.Y,
            new Vector3(0.45f, 0.44f, 0.40f));

        _windowOverlayFillGeometry = SceneMeshBuilder.CreateGeometry(windowOverlayFills);
        _windowOverlayLineGeometry = SceneMeshBuilder.CreateGeometry(windowOverlayLines);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>
    /// Draws the static wall, floor, door, blackboard, and window sky backdrop.
    /// </summary>
    public void RenderBackdrop(ShaderProgram shader)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader);

        shader.SetMatrix3(GameScene.ModelUniformName, Matrix3.Identity);
        _backdropFillGeometry.Draw(PrimitiveType.Triangles);
        _backdropLineGeometry.Draw(PrimitiveType.Lines);

        AxisAlignedBox door = ClassroomLayout.DoorBounds;
        Matrix3 knobModel = Transform2D.Compose(
            Transform2D.Scale(ClassroomLayout.AspectScaleX, 1f),
            Transform2D.Translation(door.Max.X - 0.025f, door.Center.Y - 0.03f));
        shader.SetMatrix3(GameScene.ModelUniformName, knobModel);
        _doorknobGeometry.Draw(Primitives2D.GetCirclePrimitiveType(filled: true));
    }

    /// <summary>
    /// Draws the window frame and crossbars over the window sky pane so exterior clouds appear behind the glass.
    /// </summary>
    public void RenderWindowFrameOverlay(ShaderProgram shader)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader);

        shader.SetMatrix3(GameScene.ModelUniformName, Matrix3.Identity);
        _windowOverlayFillGeometry.Draw(PrimitiveType.Triangles);
        _windowOverlayLineGeometry.Draw(PrimitiveType.Lines);
    }

    public void Render(ShaderProgram shader)
    {
        RenderBackdrop(shader);
        RenderWindowFrameOverlay(shader);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _backdropFillGeometry?.Dispose();
        _backdropLineGeometry?.Dispose();
        _doorknobGeometry?.Dispose();
        _windowOverlayFillGeometry?.Dispose();
        _windowOverlayLineGeometry?.Dispose();
    }
}
