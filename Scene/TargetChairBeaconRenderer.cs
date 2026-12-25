using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using LateAgain.Graphics;

namespace LateAgain.Scene;

/// <summary>
/// Animated beacon highlighting the empty target chair with a pulsing floor ring and
/// a bobbing floating chevron indicator driven by <c>deltaTime</c> (M2-05, M3-04, M3-05).
/// </summary>
public sealed class TargetChairBeaconRenderer : IUpdatable, IDisposable
{
    /// <summary>
    /// Oscillation phase speed in radians per second (~0.60 cycles/sec).
    /// </summary>
    public const float PulsePhaseSpeed = 3.80f;

    private const float TwoPi = MathF.PI * 2f;

    private readonly Geometry _ringOutlineGeometry;
    private readonly Geometry _chevronGeometry;

    private float _phaseRadians;
    private bool _disposed;

    public Vector2 TargetPosition { get; set; }
    public bool IsDisposed => _disposed;

    public TargetChairBeaconRenderer(Vector2 targetPosition)
    {
        TargetPosition = targetPosition;

        try
        {

        _ringOutlineGeometry = Primitives2D.CreateCircle(
            center: Vector2.Zero,
            radius: 1f,
            color: new Vector3(0.32f, 0.98f, 0.58f),
            segments: 32,
            filled: false);

        // Downward-pointing indicator arrow/chevron in local coordinates centered around (0, 0).
        var chevron = new List<float>(3 * PositionColorLayout.FloatsPerVertex);
        SceneMeshBuilder.AppendTriangle(
            chevron,
            a: new Vector2(-0.026f,  0.022f),
            b: new Vector2( 0.026f,  0.022f),
            c: new Vector2( 0.000f, -0.024f),
            color: new Vector3(1.00f, 0.88f, 0.24f));
        _chevronGeometry = SceneMeshBuilder.CreateGeometry(chevron);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Update(float deltaTime)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (deltaTime <= 0f)
        {
            return;
        }

        _phaseRadians = (_phaseRadians + (PulsePhaseSpeed * deltaTime)) % TwoPi;
    }

    /// <summary>
    /// Draws the pulsing elliptical ring on the floor underneath the target chair.
    /// </summary>
    public void RenderFloorRing(ShaderProgram shader)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader);

        float pulseFactor = 1.0f + (0.16f * MathF.Sin(_phaseRadians));
        Vector2 ringCenter = TargetPosition + new Vector2(0f, -0.045f);

        Matrix3 ringModel = Transform2D.Compose(
            Transform2D.Scale(0.082f * pulseFactor, 0.036f * pulseFactor),
            Transform2D.Translation(ringCenter));

        shader.SetMatrix3(GameScene.ModelUniformName, ringModel);
        _ringOutlineGeometry.Draw(Primitives2D.GetCirclePrimitiveType(filled: false));
    }

    /// <summary>
    /// Draws the bobbing golden arrow floating above the empty target chair.
    /// </summary>
    public void RenderFloatingChevron(ShaderProgram shader)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader);

        float bobOffset = 0.016f * MathF.Sin(_phaseRadians);
        float scaleFactor = 1.0f + (0.10f * MathF.Cos(_phaseRadians));
        Vector2 chevronPosition = TargetPosition + new Vector2(0f, 0.115f + bobOffset);

        Matrix3 chevronModel = Transform2D.Compose(
            Transform2D.Scale(scaleFactor),
            Transform2D.Translation(chevronPosition));

        shader.SetMatrix3(GameScene.ModelUniformName, chevronModel);
        _chevronGeometry.Draw(PrimitiveType.Triangles);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _ringOutlineGeometry?.Dispose();
        _chevronGeometry?.Dispose();
    }
}
