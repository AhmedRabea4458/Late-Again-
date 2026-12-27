using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using LateAgain.Graphics;

namespace LateAgain.Scene;

/// <summary>
/// Reusable classroom chair renderer supporting configurable position, dimensions,
/// and visual distinction for the player's empty target chair (M3-04).
/// </summary>
public sealed class ChairRenderer : IDisposable
{
    private readonly Geometry _standardFillGeometry;
    private readonly Geometry _targetFillGeometry;
    private readonly Geometry _standardOutlineGeometry;
    private readonly Geometry _targetOutlineGeometry;
    private bool _disposed;

    public bool IsDisposed => _disposed;

    public ChairRenderer()
    {
        try
        {
        _standardFillGeometry = BuildChairFill(
            backrestBottom: new Vector3(0.32f, 0.41f, 0.52f),
            backrestTop: new Vector3(0.40f, 0.51f, 0.64f),
            seatColor: new Vector3(0.28f, 0.36f, 0.46f),
            legColor: new Vector3(0.23f, 0.25f, 0.28f));

        // Visually distinct empty target chair with bright emerald/gold highlight palette.
        _targetFillGeometry = BuildChairFill(
            backrestBottom: new Vector3(0.16f, 0.72f, 0.45f),
            backrestTop: new Vector3(0.32f, 0.92f, 0.58f),
            seatColor: new Vector3(0.96f, 0.80f, 0.22f),
            legColor: new Vector3(0.85f, 0.68f, 0.18f));

        _standardOutlineGeometry = BuildChairOutline(new Vector3(0.15f, 0.18f, 0.22f));
        _targetOutlineGeometry = BuildChairOutline(new Vector3(0.98f, 0.94f, 0.55f));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>
    /// Renders a chair centered at <paramref name="position"/> scaled to <paramref name="size"/>.
    /// </summary>
    public void Render(ShaderProgram shader, Vector2 position, Vector2 size, bool isTarget = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader);

        Matrix3 model = Transform2D.Compose(
            Transform2D.Scale(size.X, size.Y),
            Transform2D.Translation(position));

        shader.SetMatrix3(GameScene.ModelUniformName, model);

        Geometry fill = isTarget ? _targetFillGeometry : _standardFillGeometry;
        Geometry outline = isTarget ? _targetOutlineGeometry : _standardOutlineGeometry;

        fill.Draw(PrimitiveType.Triangles);
        outline.Draw(PrimitiveType.Lines);
    }

    private static Geometry BuildChairFill(
        Vector3 backrestBottom,
        Vector3 backrestTop,
        Vector3 seatColor,
        Vector3 legColor)
    {
        var fills = new List<float>(210);

        // Front and rear chair legs + horizontal cross-stretcher in unit space [-0.5, +0.5].
        SceneMeshBuilder.AppendQuad(fills, -0.38f, -0.50f, -0.27f, -0.05f, legColor);
        SceneMeshBuilder.AppendQuad(fills,  0.27f, -0.50f,  0.38f, -0.05f, legColor);
        SceneMeshBuilder.AppendQuad(fills, -0.34f, -0.32f,  0.34f, -0.24f, legColor);

        // Vertical backrest posts extending upward behind the seat.
        SceneMeshBuilder.AppendQuad(fills, -0.36f, 0.08f, -0.26f, 0.24f, legColor);
        SceneMeshBuilder.AppendQuad(fills,  0.26f, 0.08f,  0.36f, 0.24f, legColor);

        // Horizontal seat cushion.
        SceneMeshBuilder.AppendQuad(fills, -0.44f, -0.08f, 0.44f, 0.10f, seatColor);

        // Ergonomic backrest panel.
        SceneMeshBuilder.AppendQuad(
            fills,
            -0.40f, 0.20f, 0.40f, 0.50f,
            bottomColor: backrestBottom,
            topColor: backrestTop);

        return SceneMeshBuilder.CreateGeometry(fills);
    }

    private static Geometry BuildChairOutline(Vector3 outlineColor)
    {
        var lines = new List<float>(64);
        SceneMeshBuilder.AppendRectOutline(lines, -0.40f, 0.20f, 0.40f, 0.50f, outlineColor);
        SceneMeshBuilder.AppendRectOutline(lines, -0.44f, -0.08f, 0.44f, 0.10f, outlineColor);
        return SceneMeshBuilder.CreateGeometry(lines);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _standardFillGeometry?.Dispose();
        _targetFillGeometry?.Dispose();
        _standardOutlineGeometry?.Dispose();
        _targetOutlineGeometry?.Dispose();
    }
}
