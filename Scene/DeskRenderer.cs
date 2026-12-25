using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using LateAgain.Graphics;

namespace LateAgain.Scene;

/// <summary>
/// Reusable desk renderer that draws any number of desks at configurable positions and sizes
/// from a single shared GPU mesh (M3-03).
/// </summary>
public sealed class DeskRenderer : IDisposable
{
    private readonly Geometry _studentFillGeometry;
    private readonly Geometry _teacherFillGeometry;
    private readonly Geometry _outlineGeometry;
    private bool _disposed;

    public bool IsDisposed => _disposed;

    public DeskRenderer()
    {
        try
        {
        _studentFillGeometry = BuildDeskFill(
            topLight: new Vector3(0.76f, 0.57f, 0.35f),
            topDark: new Vector3(0.66f, 0.48f, 0.28f),
            apronColor: new Vector3(0.50f, 0.35f, 0.20f),
            legColor: new Vector3(0.30f, 0.32f, 0.36f));

        _teacherFillGeometry = BuildDeskFill(
            topLight: new Vector3(0.58f, 0.38f, 0.24f),
            topDark: new Vector3(0.48f, 0.30f, 0.18f),
            apronColor: new Vector3(0.38f, 0.23f, 0.14f),
            legColor: new Vector3(0.24f, 0.25f, 0.28f));

        var outlines = new List<float>(64);
        Vector3 outlineColor = new(0.20f, 0.14f, 0.09f);
        SceneMeshBuilder.AppendRectOutline(outlines, -0.50f, 0.05f, 0.50f, 0.50f, outlineColor);
        SceneMeshBuilder.AppendRectOutline(outlines, -0.44f, -0.15f, 0.44f, 0.05f, outlineColor);
        _outlineGeometry = SceneMeshBuilder.CreateGeometry(outlines);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>
    /// Renders a desk centered at <paramref name="position"/> scaled to <paramref name="size"/>.
    /// </summary>
    public void Render(ShaderProgram shader, Vector2 position, Vector2 size, bool isTeacherDesk = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader);

        Matrix3 model = Transform2D.Compose(
            Transform2D.Scale(size.X, size.Y),
            Transform2D.Translation(position));

        shader.SetMatrix3(GameScene.ModelUniformName, model);

        Geometry fill = isTeacherDesk ? _teacherFillGeometry : _studentFillGeometry;
        fill.Draw(PrimitiveType.Triangles);
        _outlineGeometry.Draw(PrimitiveType.Lines);
    }

    private static Geometry BuildDeskFill(
        Vector3 topLight,
        Vector3 topDark,
        Vector3 apronColor,
        Vector3 legColor)
    {
        var fills = new List<float>(180);

        // Support legs (left and right) in normalized unit space [-0.5, +0.5].
        SceneMeshBuilder.AppendQuad(fills, -0.44f, -0.50f, -0.35f, 0.05f, legColor);
        SceneMeshBuilder.AppendQuad(fills,  0.35f, -0.50f,  0.44f, 0.05f, legColor);

        // Under-desk modesty panel / drawer apron.
        SceneMeshBuilder.AppendQuad(fills, -0.44f, -0.15f, 0.44f, 0.05f, apronColor);

        // Desktop surface with slight front bevel and top highlight.
        SceneMeshBuilder.AppendQuad(fills, -0.50f, 0.05f, 0.50f, 0.50f, bottomColor: topDark, topColor: topLight);

        // Small notebook sheet detail on top of the desk.
        SceneMeshBuilder.AppendQuad(fills, -0.22f, 0.14f, 0.02f, 0.40f, new Vector3(0.93f, 0.92f, 0.88f));

        return SceneMeshBuilder.CreateGeometry(fills);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _studentFillGeometry?.Dispose();
        _teacherFillGeometry?.Dispose();
        _outlineGeometry?.Dispose();
    }
}
