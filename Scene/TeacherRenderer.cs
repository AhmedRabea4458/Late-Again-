using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using LateAgain.Graphics;

namespace LateAgain.Scene;

/// <summary>
/// Renders the teacher character (head, glasses, blazer/tie torso, arms, legs, and chalkboard pointer)
/// under a shared transformation supporting configurable position and facing direction (M3-07).
/// </summary>
public sealed class TeacherRenderer : IDisposable
{
    private static readonly Vector2 HeadLocalOffset = new(0.000f, 0.084f);
    private static readonly Vector2 GlassesLocalOffset = new(0.011f, 0.086f);

    private readonly Geometry _bodyGeometry;
    private readonly Geometry _headGeometry;
    private readonly Geometry _glassesGeometry;
    private readonly Geometry _pointerGeometry;
    private bool _disposed;

    public bool IsDisposed => _disposed;

    public TeacherRenderer()
    {
        try
        {
        var body = new List<float>(300);

        Vector3 shoeColor = new(0.16f, 0.14f, 0.13f);
        Vector3 slacksColor = new(0.22f, 0.23f, 0.27f);
        Vector3 blazerBottom = new(0.26f, 0.20f, 0.34f);
        Vector3 blazerTop = new(0.36f, 0.28f, 0.46f);
        Vector3 shirtColor = new(0.94f, 0.94f, 0.96f);
        Vector3 tieColor = new(0.82f, 0.18f, 0.22f);
        Vector3 skinColor = new(0.93f, 0.77f, 0.64f);
        Vector3 hairColor = new(0.34f, 0.26f, 0.22f);

        // Legs and dress shoes.
        SceneMeshBuilder.AppendQuad(body, -0.018f, -0.108f, -0.003f, -0.030f, slacksColor);
        SceneMeshBuilder.AppendQuad(body,  0.003f, -0.108f,  0.018f, -0.030f, slacksColor);
        SceneMeshBuilder.AppendQuad(body, -0.020f, -0.120f, -0.002f, -0.106f, shoeColor);
        SceneMeshBuilder.AppendQuad(body,  0.002f, -0.120f,  0.024f, -0.106f, shoeColor);

        // Formal blazer torso.
        SceneMeshBuilder.AppendQuad(
            body,
            -0.024f, -0.032f, 0.024f, 0.056f,
            bottomColor: blazerBottom,
            topColor: blazerTop);

        // White collar shirt inset and red tie.
        SceneMeshBuilder.AppendQuad(body, -0.008f, 0.008f, 0.010f, 0.055f, shirtColor);
        SceneMeshBuilder.AppendQuad(body, -0.002f, -0.014f, 0.005f, 0.048f, tieColor);

        // Back arm at side (-X) and forward teaching arm (+X) holding the pointer stick.
        SceneMeshBuilder.AppendQuad(body, -0.032f, -0.012f, -0.022f, 0.048f, blazerBottom);
        SceneMeshBuilder.AppendQuad(body,  0.022f,  0.014f,  0.044f, 0.034f, blazerTop);
        SceneMeshBuilder.AppendQuad(body,  0.042f,  0.015f,  0.050f, 0.031f, skinColor);

        // Neat hair crown & back hair bun (-X side).
        SceneMeshBuilder.AppendQuad(body, -0.021f, 0.104f, 0.018f, 0.120f, hairColor);
        SceneMeshBuilder.AppendQuad(body, -0.028f, 0.084f, -0.016f, 0.106f, hairColor);

        _bodyGeometry = SceneMeshBuilder.CreateGeometry(body);

        _headGeometry = Primitives2D.CreateCircle(
            center: Vector2.Zero,
            radius: 0.032f,
            color: skinColor,
            segments: 24,
            filled: true);

        _glassesGeometry = Primitives2D.CreateCircle(
            center: Vector2.Zero,
            radius: 0.009f,
            color: new Vector3(0.14f, 0.16f, 0.20f),
            segments: 14,
            filled: false);

        // Wooden teaching pointer extending forward in +X local direction.
        _pointerGeometry = Primitives2D.CreateLine(
            startPosition: new Vector2(0.046f, 0.023f),
            endPosition: new Vector2(0.095f, 0.078f),
            color: new Vector3(0.88f, 0.72f, 0.38f));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>
    /// Renders the assembled teacher character at <paramref name="position"/> oriented toward <paramref name="facingDirection"/>.
    /// </summary>
    /// <param name="shader">Active shader program.</param>
    /// <param name="position">World-space center position of the teacher.</param>
    /// <param name="facingDirection">2D facing direction vector (negative X faces left, non-negative X faces right).</param>
    /// <param name="uniformScale">Optional uniform scale multiplier.</param>
    public void Render(
        ShaderProgram shader,
        Vector2 position,
        Vector2 facingDirection,
        float uniformScale = 1f)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader);

        Matrix3 horizontalFlip = facingDirection.X < 0f
            ? Transform2D.ReflectionY()
            : Matrix3.Identity;

        Matrix3 rootModel = Transform2D.Compose(
            horizontalFlip,
            Transform2D.Scale(uniformScale),
            Transform2D.Translation(position));

        Matrix3 headLocal = Transform2D.Compose(
            Transform2D.Scale(ClassroomLayout.AspectScaleX, 1f),
            Transform2D.Translation(HeadLocalOffset));
        shader.SetMatrix3(GameScene.ModelUniformName, Transform2D.Compose(headLocal, rootModel));
        _headGeometry.Draw(Primitives2D.GetCirclePrimitiveType(filled: true));

        shader.SetMatrix3(GameScene.ModelUniformName, rootModel);
        _bodyGeometry.Draw(PrimitiveType.Triangles);
        _pointerGeometry.Draw(PrimitiveType.Lines);

        Matrix3 glassesLocal = Transform2D.Compose(
            Transform2D.Scale(ClassroomLayout.AspectScaleX, 1f),
            Transform2D.Translation(GlassesLocalOffset));
        shader.SetMatrix3(GameScene.ModelUniformName, Transform2D.Compose(glassesLocal, rootModel));
        _glassesGeometry.Draw(Primitives2D.GetCirclePrimitiveType(filled: false));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _bodyGeometry?.Dispose();
        _headGeometry?.Dispose();
        _glassesGeometry?.Dispose();
        _pointerGeometry?.Dispose();
    }
}
