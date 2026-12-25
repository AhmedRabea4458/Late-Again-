using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using LateAgain.Graphics;

namespace LateAgain.Scene;

/// <summary>
/// Renders the student player character (head, hoodie torso, backpack, arms, and legs)
/// grouped under a shared 2D world transformation (M3-06).
/// </summary>
public sealed class PlayerRenderer : IDisposable
{
    private const float FootLocalY = -0.100f;
    private const float CrouchScaleX = 1.08f;
    private const float CrouchScaleY = 0.65f;

    private static readonly Vector2 HeadLocalOffset = new(0.002f, 0.068f);
    private static readonly Vector2 EyeLocalOffset = new(0.011f, 0.071f);

    private readonly Geometry _bodyGeometry;
    private readonly Geometry _headGeometry;
    private readonly Geometry _eyeGeometry;
    private bool _disposed;

    public bool IsDisposed => _disposed;

    public PlayerRenderer()
    {
        try
        {
        var body = new List<float>(270);

        Vector3 shoeColor = new(0.92f, 0.92f, 0.95f);
        Vector3 jeansColor = new(0.18f, 0.29f, 0.48f);
        Vector3 backpackColor = new(0.86f, 0.52f, 0.16f);
        Vector3 hoodieBottom = new(0.16f, 0.62f, 0.86f);
        Vector3 hoodieTop = new(0.26f, 0.76f, 0.96f);
        Vector3 sleeveColor = new(0.14f, 0.55f, 0.78f);
        Vector3 skinColor = new(0.96f, 0.80f, 0.66f);
        Vector3 capColor = new(0.90f, 0.26f, 0.28f);

        // Left and right legs + sneakers (local origin at character center).
        SceneMeshBuilder.AppendQuad(body, -0.017f, -0.088f, -0.003f, -0.025f, jeansColor);
        SceneMeshBuilder.AppendQuad(body,  0.003f, -0.088f,  0.017f, -0.025f, jeansColor);
        SceneMeshBuilder.AppendQuad(body, -0.019f, -0.100f, -0.001f, -0.086f, shoeColor);
        SceneMeshBuilder.AppendQuad(body,  0.002f, -0.100f,  0.023f, -0.086f, shoeColor);

        // Backpack worn on the student's back (-X side when facing +X).
        SceneMeshBuilder.AppendQuad(body, -0.036f, -0.012f, -0.018f, 0.040f, backpackColor);

        // Hoodie torso.
        SceneMeshBuilder.AppendQuad(
            body,
            -0.020f, -0.028f, 0.020f, 0.044f,
            bottomColor: hoodieBottom,
            topColor: hoodieTop);

        // Arms and hands.
        SceneMeshBuilder.AppendQuad(body, -0.027f, -0.014f, -0.017f, 0.036f, sleeveColor);
        SceneMeshBuilder.AppendQuad(body,  0.017f, -0.010f,  0.028f, 0.036f, sleeveColor);
        SceneMeshBuilder.AppendQuad(body,  0.018f, -0.020f,  0.028f, -0.010f, skinColor);

        // Baseball cap crown + forward visor (+X direction).
        SceneMeshBuilder.AppendQuad(body, -0.019f, 0.086f, 0.019f, 0.102f, capColor);
        SceneMeshBuilder.AppendQuad(body,  0.006f, 0.084f, 0.032f, 0.092f, capColor);

        _bodyGeometry = SceneMeshBuilder.CreateGeometry(body);

        _headGeometry = Primitives2D.CreateCircle(
            center: Vector2.Zero,
            radius: 0.029f,
            color: skinColor,
            segments: 24,
            filled: true);

        _eyeGeometry = Primitives2D.CreateCircle(
            center: Vector2.Zero,
            radius: 0.005f,
            color: new Vector3(0.12f, 0.13f, 0.16f),
            segments: 10,
            filled: true);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>
    /// Renders the assembled student character at <paramref name="position"/>.
    /// </summary>
    /// <param name="shader">Active shader program.</param>
    /// <param name="position">World-space center position of the character.</param>
    /// <param name="facingSign">Horizontal facing sign (<c>&gt;= 0</c> faces right, <c>&lt; 0</c> faces left).</param>
    /// <param name="uniformScale">Optional uniform scale multiplier.</param>
    /// <param name="isCrouching">When <see langword="true"/>, visually ducks the character around its feet pivot.</param>
    public void Render(
        ShaderProgram shader,
        Vector2 position,
        float facingSign = 1f,
        float uniformScale = 1f,
        bool isCrouching = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader);

        Matrix3 localOrientation = facingSign < 0f
            ? Transform2D.ReflectionY()
            : Matrix3.Identity;

        Matrix3 crouchTransform = isCrouching
            ? Transform2D.Around(
                new Vector2(0f, FootLocalY),
                Transform2D.Scale(CrouchScaleX, CrouchScaleY))
            : Matrix3.Identity;

        Matrix3 rootModel = Transform2D.Compose(
            Transform2D.Compose(localOrientation, crouchTransform),
            Transform2D.Scale(uniformScale),
            Transform2D.Translation(position));

        // Head circle is drawn behind the cap visor, then body/cap, then eye on top.
        Matrix3 headLocal = Transform2D.Compose(
            Transform2D.Scale(ClassroomLayout.AspectScaleX, 1f),
            Transform2D.Translation(HeadLocalOffset));
        shader.SetMatrix3(GameScene.ModelUniformName, Transform2D.Compose(headLocal, rootModel));
        _headGeometry.Draw(Primitives2D.GetCirclePrimitiveType(filled: true));

        shader.SetMatrix3(GameScene.ModelUniformName, rootModel);
        _bodyGeometry.Draw(PrimitiveType.Triangles);

        Matrix3 eyeLocal = Transform2D.Compose(
            Transform2D.Scale(ClassroomLayout.AspectScaleX, 1f),
            Transform2D.Translation(EyeLocalOffset));
        shader.SetMatrix3(GameScene.ModelUniformName, Transform2D.Compose(eyeLocal, rootModel));
        _eyeGeometry.Draw(Primitives2D.GetCirclePrimitiveType(filled: true));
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
        _eyeGeometry?.Dispose();
    }
}
