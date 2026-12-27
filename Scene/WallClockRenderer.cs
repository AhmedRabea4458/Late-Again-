using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using LateAgain.Graphics;

namespace LateAgain.Scene;

/// <summary>
/// Animated classroom wall clock whose hands rotate continuously using <c>deltaTime</c> (M2-05).
/// </summary>
public sealed class WallClockRenderer : IUpdatable, IDisposable
{
    /// <summary>
    /// Clockwise angular speed of the red sweep hand in radians per second.
    /// </summary>
    public const float SweepHandAngularSpeed = 1.60f;

    /// <summary>
    /// Clockwise angular speed of the dark minute hand in radians per second.
    /// </summary>
    public const float MinuteHandAngularSpeed = 0.22f;

    private const float TwoPi = MathF.PI * 2f;

    private readonly Geometry _rimGeometry;
    private readonly Geometry _faceGeometry;
    private readonly Geometry _ticksGeometry;
    private readonly Geometry _minuteHandGeometry;
    private readonly Geometry _sweepHandGeometry;
    private readonly Geometry _centerCapGeometry;

    private float _sweepAngleRadians;
    private float _minuteAngleRadians = 0.85f;
    private bool _disposed;

    public Vector2 Position { get; set; }
    public bool IsDisposed => _disposed;

    public WallClockRenderer(Vector2 position)
    {
        Position = position;

        try
        {

        _rimGeometry = Primitives2D.CreateCircle(
            center: Vector2.Zero,
            radius: 0.115f,
            color: new Vector3(0.28f, 0.22f, 0.18f),
            segments: 36,
            filled: true);

        _faceGeometry = Primitives2D.CreateCircle(
            center: Vector2.Zero,
            radius: 0.098f,
            color: new Vector3(0.97f, 0.96f, 0.93f),
            segments: 36,
            filled: true);

        var ticks = new List<float>(12 * 2 * PositionColorLayout.FloatsPerVertex);
        Vector3 tickColor = new(0.22f, 0.22f, 0.25f);
        for (int i = 0; i < 12; i++)
        {
            float angle = (TwoPi * i) / 12f;
            float innerRadius = (i % 3 == 0) ? 0.072f : 0.081f;
            float outerRadius = 0.091f;
            Vector2 dir = new(MathF.Cos(angle), MathF.Sin(angle));
            SceneMeshBuilder.AppendLine(ticks, dir * innerRadius, dir * outerRadius, tickColor);
        }
        _ticksGeometry = SceneMeshBuilder.CreateGeometry(ticks);

        // Hands are authored pointing straight up (+Y) at angle = 0 so negative rotation sweeps clockwise.
        var minuteHand = new List<float>(30);
        SceneMeshBuilder.AppendQuad(minuteHand, -0.005f, -0.010f, 0.005f, 0.068f, new Vector3(0.18f, 0.20f, 0.24f));
        _minuteHandGeometry = SceneMeshBuilder.CreateGeometry(minuteHand);

        var sweepHand = new List<float>(30);
        SceneMeshBuilder.AppendQuad(sweepHand, -0.003f, -0.015f, 0.003f, 0.084f, new Vector3(0.86f, 0.20f, 0.18f));
        _sweepHandGeometry = SceneMeshBuilder.CreateGeometry(sweepHand);

        _centerCapGeometry = Primitives2D.CreateCircle(
            center: Vector2.Zero,
            radius: 0.009f,
            color: new Vector3(0.20f, 0.20f, 0.22f),
            segments: 12,
            filled: true);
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

        _sweepAngleRadians = (_sweepAngleRadians + (SweepHandAngularSpeed * deltaTime)) % TwoPi;
        _minuteAngleRadians = (_minuteAngleRadians + (MinuteHandAngularSpeed * deltaTime)) % TwoPi;
    }

    public void Render(ShaderProgram shader)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader);

        Matrix3 isotropicToWorld = Transform2D.Compose(
            Transform2D.Scale(ClassroomLayout.AspectScaleX, 1f),
            Transform2D.Translation(Position));

        PrimitiveType filledCircleMode = Primitives2D.GetCirclePrimitiveType(filled: true);

        shader.SetMatrix3(GameScene.ModelUniformName, isotropicToWorld);
        _rimGeometry.Draw(filledCircleMode);
        _faceGeometry.Draw(filledCircleMode);
        _ticksGeometry.Draw(PrimitiveType.Lines);

        Matrix3 minuteModel = Transform2D.Compose(
            Transform2D.Rotation(-_minuteAngleRadians),
            isotropicToWorld);
        shader.SetMatrix3(GameScene.ModelUniformName, minuteModel);
        _minuteHandGeometry.Draw(PrimitiveType.Triangles);

        Matrix3 sweepModel = Transform2D.Compose(
            Transform2D.Rotation(-_sweepAngleRadians),
            isotropicToWorld);
        shader.SetMatrix3(GameScene.ModelUniformName, sweepModel);
        _sweepHandGeometry.Draw(PrimitiveType.Triangles);

        shader.SetMatrix3(GameScene.ModelUniformName, isotropicToWorld);
        _centerCapGeometry.Draw(filledCircleMode);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _rimGeometry?.Dispose();
        _faceGeometry?.Dispose();
        _ticksGeometry?.Dispose();
        _minuteHandGeometry?.Dispose();
        _sweepHandGeometry?.Dispose();
        _centerCapGeometry?.Dispose();
    }
}
