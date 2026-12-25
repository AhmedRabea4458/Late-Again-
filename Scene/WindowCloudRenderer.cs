using System;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using LateAgain.Graphics;

namespace LateAgain.Scene;

/// <summary>
/// Animated exterior cloud visible through the classroom window that drifts horizontally
/// at a slow, steady linear speed in world units per second (M2-05).
/// </summary>
public sealed class WindowCloudRenderer : IUpdatable, IDisposable
{
    /// <summary>
    /// Horizontal linear drift speed in world units per second.
    /// </summary>
    public const float DriftSpeedUnitsPerSecond = 0.075f;

    /// <summary>
    /// Maximum horizontal excursion from <see cref="AnchorPosition"/> so the cloud remains inside the window glass.
    /// </summary>
    public const float MaxHorizontalOffset = 0.048f;

    private static readonly (Vector2 Offset, Vector2 Scale)[] PuffTransforms =
    {
        (new Vector2(-0.024f, -0.006f), new Vector2(0.022f, 0.024f)),
        (new Vector2( 0.000f,  0.008f), new Vector2(0.028f, 0.032f)),
        (new Vector2( 0.025f, -0.004f), new Vector2(0.021f, 0.023f))
    };

    private readonly Geometry _puffGeometry;
    private float _horizontalOffset;
    private float _direction = 1f;
    private bool _disposed;

    public Vector2 AnchorPosition { get; set; }
    public bool IsDisposed => _disposed;

    public WindowCloudRenderer(Vector2 anchorPosition)
    {
        AnchorPosition = anchorPosition;

        try
        {
            _puffGeometry = Primitives2D.CreateCircle(
                center: Vector2.Zero,
                radius: 1f,
                color: new Vector3(0.96f, 0.98f, 1.00f),
                segments: 20,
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

        _horizontalOffset += _direction * DriftSpeedUnitsPerSecond * deltaTime;

        if (_horizontalOffset >= MaxHorizontalOffset)
        {
            _horizontalOffset = MaxHorizontalOffset;
            _direction = -1f;
        }
        else if (_horizontalOffset <= -MaxHorizontalOffset)
        {
            _horizontalOffset = -MaxHorizontalOffset;
            _direction = 1f;
        }
    }

    public void Render(ShaderProgram shader)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader);

        Vector2 cloudCenter = AnchorPosition + new Vector2(_horizontalOffset, 0f);
        PrimitiveType filledMode = Primitives2D.GetCirclePrimitiveType(filled: true);

        for (int i = 0; i < PuffTransforms.Length; i++)
        {
            (Vector2 localOffset, Vector2 scale) = PuffTransforms[i];
            Matrix3 model = Transform2D.Compose(
                Transform2D.Scale(scale.X, scale.Y),
                Transform2D.Translation(cloudCenter + localOffset));

            shader.SetMatrix3(GameScene.ModelUniformName, model);
            _puffGeometry.Draw(filledMode);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _puffGeometry?.Dispose();
    }
}
