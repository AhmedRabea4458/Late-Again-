using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using LateAgain.Graphics;

namespace LateAgain.Scene;

/// <summary>
/// Renders a crumpled <see cref="PaperProjectile"/> through the shared vertex-color and
/// <see cref="Transform2D"/> pipeline without mutating projectile or gameplay state (M5-01).
/// </summary>
public sealed class PaperProjectileRenderer : IDisposable
{
    private const int PaperBallSegments = 14;

    private readonly Geometry _outerRimGeometry;
    private readonly Geometry _innerCoreGeometry;
    private readonly Geometry _creaseLineGeometry;
    private bool _disposed;

    public bool IsDisposed => _disposed;

    public PaperProjectileRenderer()
    {
        try
        {
        // Slightly faceted 14-segment circle silhouette gives a crumpled paper-ball feel.
        _outerRimGeometry = Primitives2D.CreateCircle(
            center: Vector2.Zero,
            radius: 1.00f,
            color: new Vector3(0.74f, 0.72f, 0.67f),
            segments: PaperBallSegments,
            filled: true);

        _innerCoreGeometry = Primitives2D.CreateCircle(
            center: Vector2.Zero,
            radius: 0.84f,
            color: new Vector3(0.97f, 0.96f, 0.92f),
            segments: PaperBallSegments,
            filled: true);

        // Interior crumple fold lines authored in unit circle space [-1, +1].
        var creases = new List<float>(6 * PositionColorLayout.FloatsPerVertex);
        Vector3 creaseColor = new(0.68f, 0.66f, 0.61f);
        SceneMeshBuilder.AppendLine(creases, new Vector2(-0.52f,  0.18f), new Vector2( 0.14f, -0.10f), creaseColor);
        SceneMeshBuilder.AppendLine(creases, new Vector2( 0.14f, -0.10f), new Vector2( 0.48f,  0.34f), creaseColor);
        SceneMeshBuilder.AppendLine(creases, new Vector2(-0.18f, -0.50f), new Vector2( 0.22f,  0.24f), creaseColor);
        _creaseLineGeometry = SceneMeshBuilder.CreateGeometry(creases);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>
    /// Renders <paramref name="projectile"/> at its current world position when <see cref="PaperProjectile.IsActive"/> is true.
    /// Does nothing when the projectile is inactive.
    /// </summary>
    public void Render(ShaderProgram shader, PaperProjectile projectile)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader);
        ArgumentNullException.ThrowIfNull(projectile);

        if (!projectile.IsActive)
        {
            return;
        }

        Vector2 dir = projectile.Direction;
        float orientationRadians = dir.LengthSquared > 1e-8f
            ? MathF.Atan2(dir.Y, dir.X)
            : 0f;

        Render(shader, projectile.Position, projectile.Radius, orientationRadians);
    }

    /// <summary>
    /// Renders a crumpled paper ball at <paramref name="position"/> with configurable world <paramref name="radius"/>
    /// and local <paramref name="rotationRadians"/>.
    /// </summary>
    public void Render(
        ShaderProgram shader,
        Vector2 position,
        float radius = PaperProjectile.DefaultRadius,
        float rotationRadians = 0f)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader);

        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) ||
            !float.IsFinite(radius) || radius <= 0f ||
            !float.IsFinite(rotationRadians))
        {
            return;
        }

        // Row-vector order: rotate in isotropic unit space -> aspect-corrected world scale -> world translation.
        Matrix3 model = Transform2D.Compose(
            Transform2D.Rotation(rotationRadians),
            Transform2D.Scale(radius * ClassroomLayout.AspectScaleX, radius),
            Transform2D.Translation(position));

        shader.SetMatrix3(GameScene.ModelUniformName, model);

        PrimitiveType filledCircleMode = Primitives2D.GetCirclePrimitiveType(filled: true);
        _outerRimGeometry.Draw(filledCircleMode);
        _innerCoreGeometry.Draw(filledCircleMode);
        _creaseLineGeometry.Draw(PrimitiveType.Lines);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _outerRimGeometry?.Dispose();
        _innerCoreGeometry?.Dispose();
        _creaseLineGeometry?.Dispose();
    }
}
