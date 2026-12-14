using System;
using OpenTK.Mathematics;

namespace LateAgain.Graphics;

/// <summary>
/// CPU-side 2D affine transformations expressed as homogeneous 3x3 OpenTK <see cref="Matrix3"/> matrices.
/// </summary>
/// <remarks>
/// <para>
/// <b>Convention: row vectors.</b> A point is the row vector <c>(x, y, 1)</c> and a direction is
/// <c>(x, y, 0)</c>. They are multiplied from the left, <c>result = point * matrix</c>, which is exactly
/// what <see cref="Vector3.TransformRow(Vector3, Matrix3)"/> computes. Consequently the translation
/// component lives in <see cref="Matrix3.Row2"/> (the bottom row) rather than in the last column.
/// </para>
/// <para>
/// <b>Composition order.</b> Because vectors are row vectors, matrices compose left to right in the order
/// the transformations are applied: <c>Compose(first, second) = first * second</c>, since
/// <c>point * first * second</c> applies <c>first</c> and then <c>second</c>. "Scale, then rotate, then
/// translate" is therefore written <c>Scale(...) * Rotation(...) * Translation(...)</c>.
/// </para>
/// <para>
/// <b>Rotation</b> is counter-clockwise and measured in radians, matching OpenTK's own
/// <see cref="Matrix3.CreateRotationZ(float)"/> (whose rows are <c>(cos, sin, 0)</c> and
/// <c>(-sin, cos, 0)</c>). This is the transpose of the column-vector/OpenGL textbook form.
/// </para>
/// <para>
/// Note for the future GPU integration milestone: this layout is the transpose of the matrix GLSL
/// evaluates, so uploading it with <c>transpose: false</c> and evaluating
/// <c>uModel * vec3(aPosition, 1.0)</c> yields the same result as <see cref="TransformPoint(in Matrix3, Vector2)"/>.
/// </para>
/// </remarks>
public static class Transform2D
{
    /// <summary>
    /// Creates a translation matrix that offsets a point by <paramref name="x"/> and <paramref name="y"/>.
    /// Directions are unaffected because their homogeneous coordinate is 0.
    /// </summary>
    /// <remarks>
    /// <code>
    /// | 1  0  0 |
    /// | 0  1  0 |
    /// | x  y  1 |
    /// </code>
    /// </remarks>
    /// <param name="x">Translation along the X axis.</param>
    /// <param name="y">Translation along the Y axis.</param>
    /// <exception cref="ArgumentOutOfRangeException">A component is NaN or infinity.</exception>
    public static Matrix3 Translation(float x, float y)
    {
        EnsureFinite(x, nameof(x));
        EnsureFinite(y, nameof(y));

        return new Matrix3(
            1f, 0f, 0f,
            0f, 1f, 0f,
            x,  y,  1f);
    }

    /// <summary>
    /// Creates a translation matrix from a 2D offset vector.
    /// </summary>
    /// <remarks>
    /// <code>
    /// | 1  0  0 |
    /// | 0  1  0 |
    /// | x  y  1 |
    /// </code>
    /// </remarks>
    /// <param name="translation">Translation offset.</param>
    /// <exception cref="ArgumentException">A component is NaN or infinity.</exception>
    public static Matrix3 Translation(in Vector2 translation)
    {
        EnsureFinite(translation, nameof(translation));
        return Translation(translation.X, translation.Y);
    }

    /// <summary>
    /// Creates a counter-clockwise rotation matrix about the origin.
    /// </summary>
    /// <remarks>
    /// <code>
    /// |  cos(a)  sin(a)  0 |
    /// | -sin(a)  cos(a)  0 |
    /// |    0       0     1 |
    /// </code>
    /// Under the row-vector convention this maps <c>(1, 0)</c> to <c>(cos(a), sin(a))</c>, i.e. a
    /// counter-clockwise rotation. The matrix is identical to OpenTK's
    /// <see cref="Matrix3.CreateRotationZ(float)"/>.
    /// </remarks>
    /// <param name="radians">Counter-clockwise rotation angle in radians.</param>
    /// <exception cref="ArgumentOutOfRangeException">The angle is NaN or infinity.</exception>
    public static Matrix3 Rotation(float radians)
    {
        EnsureFinite(radians, nameof(radians));

        float cos = MathF.Cos(radians);
        float sin = MathF.Sin(radians);

        return new Matrix3(
             cos, sin, 0f,
            -sin, cos, 0f,
             0f,  0f, 1f);
    }

    /// <summary>
    /// Creates an independent per-axis scale matrix about the origin.
    /// </summary>
    /// <remarks>
    /// <code>
    /// | sx  0   0 |
    /// | 0   sy  0 |
    /// | 0   0   1 |
    /// </code>
    /// </remarks>
    /// <param name="x">Scale factor along the X axis.</param>
    /// <param name="y">Scale factor along the Y axis.</param>
    /// <exception cref="ArgumentOutOfRangeException">A scale factor is NaN or infinity.</exception>
    public static Matrix3 Scale(float x, float y)
    {
        EnsureFinite(x, nameof(x));
        EnsureFinite(y, nameof(y));

        return new Matrix3(
            x, 0f, 0f,
            0f, y, 0f,
            0f, 0f, 1f);
    }

    /// <summary>
    /// Creates a uniform scale matrix about the origin.
    /// </summary>
    /// <param name="uniformScale">Scale factor applied to both axes.</param>
    /// <exception cref="ArgumentOutOfRangeException">The scale factor is NaN or infinity.</exception>
    public static Matrix3 Scale(float uniformScale)
    {
        EnsureFinite(uniformScale, nameof(uniformScale));
        return Scale(uniformScale, uniformScale);
    }

    /// <summary>
    /// Creates a reflection across the X axis: <c>(x, y)</c> becomes <c>(x, -y)</c>.
    /// </summary>
    /// <remarks>
    /// <code>
    /// |  1  0  0 |
    /// |  0 -1  0 |
    /// |  0  0  1 |
    /// </code>
    /// </remarks>
    public static Matrix3 ReflectionX() =>
        new Matrix3(
            1f,  0f, 0f,
            0f, -1f, 0f,
            0f,  0f, 1f);

    /// <summary>
    /// Creates a reflection across the Y axis: <c>(x, y)</c> becomes <c>(-x, y)</c>.
    /// </summary>
    /// <remarks>
    /// <code>
    /// | -1  0  0 |
    /// |  0  1  0 |
    /// |  0  0  1 |
    /// </code>
    /// </remarks>
    public static Matrix3 ReflectionY() =>
        new Matrix3(
            -1f, 0f, 0f,
             0f, 1f, 0f,
             0f, 0f, 1f);

    /// <summary>
    /// Creates a shear matrix about the origin.
    /// </summary>
    /// <remarks>
    /// <code>
    /// | 1       shearY  0 |
    /// | shearX  1       0 |
    /// | 0       0       1 |
    /// </code>
    /// A point becomes <c>(x + shearX * y, y + shearY * x)</c>, so <paramref name="shearX"/> skews X
    /// as a function of Y and <paramref name="shearY"/> skews Y as a function of X.
    /// </remarks>
    /// <param name="shearX">X skew factor applied as a function of Y.</param>
    /// <param name="shearY">Y skew factor applied as a function of X.</param>
    /// <exception cref="ArgumentOutOfRangeException">A shear factor is NaN or infinity.</exception>
    public static Matrix3 Shear(float shearX, float shearY)
    {
        EnsureFinite(shearX, nameof(shearX));
        EnsureFinite(shearY, nameof(shearY));

        return new Matrix3(
            1f,      shearY, 0f,
            shearX,  1f,     0f,
            0f,      0f,     1f);
    }

    /// <summary>
    /// Composes two transformations, applying <paramref name="first"/> and then <paramref name="second"/>.
    /// </summary>
    /// <remarks>
    /// Row-vector convention: <c>point * (first * second)</c> equals
    /// <c>(point * first) * second</c>, so the left operand runs first.
    /// Example: scale, then rotate, then translate is
    /// <c>Compose(Scale(...), Rotation(...), Translation(...))</c>.
    /// </remarks>
    /// <param name="first">Transformation applied first (leftmost).</param>
    /// <param name="second">Transformation applied second (rightmost).</param>
    /// <returns>The combined transformation <c>first * second</c>.</returns>
    /// <exception cref="ArgumentException">A matrix contains NaN or infinity.</exception>
    public static Matrix3 Compose(in Matrix3 first, in Matrix3 second)
    {
        EnsureFinite(first, nameof(first));
        EnsureFinite(second, nameof(second));

        return first * second;
    }

    /// <summary>
    /// Composes three transformations, applying them from left to right:
    /// <paramref name="first"/>, then <paramref name="second"/>, then <paramref name="third"/>.
    /// </summary>
    /// <remarks>
    /// Equivalent to <c>Compose(Compose(first, second), third)</c>.
    /// Example: scale, then rotate, then translate is
    /// <c>Compose(Scale(...), Rotation(...), Translation(...))</c>.
    /// </remarks>
    /// <param name="first">Transformation applied first (leftmost).</param>
    /// <param name="second">Transformation applied second.</param>
    /// <param name="third">Transformation applied third (rightmost).</param>
    /// <returns>The combined transformation <c>first * second * third</c>.</returns>
    /// <exception cref="ArgumentException">A matrix contains NaN or infinity.</exception>
    public static Matrix3 Compose(in Matrix3 first, in Matrix3 second, in Matrix3 third)
    {
        EnsureFinite(first, nameof(first));
        EnsureFinite(second, nameof(second));
        EnsureFinite(third, nameof(third));

        return first * second * third;
    }

    /// <summary>
    /// Wraps a transformation so it happens around <paramref name="pivot"/> instead of the origin,
    /// leaving the pivot itself fixed.
    /// </summary>
    /// <remarks>
    /// Row-vector order: move the pivot to the origin, apply the transform, then move it back:
    /// <c>T(-pivot) * transform * T(pivot)</c>.
    /// </remarks>
    /// <param name="pivot">Point that must stay fixed.</param>
    /// <param name="transform">Transformation to apply around the pivot.</param>
    /// <returns>The pivoted transformation.</returns>
    /// <exception cref="ArgumentException">The pivot or the matrix contains NaN or infinity.</exception>
    public static Matrix3 Around(in Vector2 pivot, in Matrix3 transform)
    {
        EnsureFinite(pivot, nameof(pivot));
        EnsureFinite(transform, nameof(transform));

        return Translation(-pivot) * transform * Translation(pivot);
    }

    /// <summary>
    /// Applies <paramref name="matrix"/> to a point using the homogeneous coordinate 1.
    /// </summary>
    /// <remarks>
    /// Delegates to <see cref="Vector3.TransformRow(Vector3, Matrix3)"/> so the CPU result matches the
    /// row-vector convention exactly.
    /// </remarks>
    /// <param name="matrix">Transformation to apply.</param>
    /// <param name="point">Point to transform.</param>
    /// <returns>The transformed point.</returns>
    /// <exception cref="ArgumentException">The point contains NaN or infinity.</exception>
    public static Vector2 TransformPoint(in Matrix3 matrix, Vector2 point)
    {
        EnsureFinite(point, nameof(point));

        Vector3 transformed = Vector3.TransformRow(new Vector3(point.X, point.Y, 1f), matrix);
        return new Vector2(transformed.X, transformed.Y);
    }

    /// <summary>
    /// Applies <paramref name="matrix"/> to a direction using the homogeneous coordinate 0, so any
    /// translation in the matrix is ignored.
    /// </summary>
    /// <param name="matrix">Transformation to apply.</param>
    /// <param name="direction">Direction to transform.</param>
    /// <returns>The transformed direction.</returns>
    /// <exception cref="ArgumentException">The direction contains NaN or infinity.</exception>
    public static Vector2 TransformDirection(in Matrix3 matrix, Vector2 direction)
    {
        EnsureFinite(direction, nameof(direction));

        Vector3 transformed = Vector3.TransformRow(new Vector3(direction.X, direction.Y, 0f), matrix);
        return new Vector2(transformed.X, transformed.Y);
    }

    private static void EnsureFinite(float value, string paramName)
    {
        if (!float.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                value,
                "Value must be a finite number; NaN and infinity are not allowed.");
        }
    }

    private static void EnsureFinite(in Vector2 value, string paramName)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
        {
            throw new ArgumentException(
                "Coordinates must be finite numbers; NaN and infinity are not allowed.",
                paramName);
        }
    }

    private static void EnsureFinite(in Matrix3 value, string paramName)
    {
        if (!IsFinite(value.M11) || !IsFinite(value.M12) || !IsFinite(value.M13) ||
            !IsFinite(value.M21) || !IsFinite(value.M22) || !IsFinite(value.M23) ||
            !IsFinite(value.M31) || !IsFinite(value.M32) || !IsFinite(value.M33))
        {
            throw new ArgumentException(
                "Matrix elements must be finite numbers; NaN and infinity are not allowed.",
                paramName);
        }

        static bool IsFinite(float component) => float.IsFinite(component);
    }
}
