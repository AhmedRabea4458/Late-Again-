using System;
using OpenTK.Mathematics;

namespace LateAgain.Graphics;

public static class Transform2D
{
    
    public static Matrix3 Translation(float x, float y)
    {
        EnsureFinite(x, nameof(x));
        EnsureFinite(y, nameof(y));

        return new Matrix3(
            1f, 0f, 0f,
            0f, 1f, 0f,
            x,  y,  1f);
    }

 
    public static Matrix3 Translation(in Vector2 translation)
    {
        EnsureFinite(translation, nameof(translation));
        return Translation(translation.X, translation.Y);
    }

    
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

   
    public static Matrix3 Scale(float x, float y)
    {
        EnsureFinite(x, nameof(x));
        EnsureFinite(y, nameof(y));

        return new Matrix3(
            x, 0f, 0f,
            0f, y, 0f,
            0f, 0f, 1f);
    }

    public static Matrix3 Scale(float uniformScale)
    {
        EnsureFinite(uniformScale, nameof(uniformScale));
        return Scale(uniformScale, uniformScale);
    }

   
    public static Matrix3 ReflectionX() =>
        new Matrix3(
            1f,  0f, 0f,
            0f, -1f, 0f,
            0f,  0f, 1f);

    public static Matrix3 ReflectionY() =>
        new Matrix3(
            -1f, 0f, 0f,
             0f, 1f, 0f,
             0f, 0f, 1f);

    public static Matrix3 Shear(float shearX, float shearY)
    {
        EnsureFinite(shearX, nameof(shearX));
        EnsureFinite(shearY, nameof(shearY));

        return new Matrix3(
            1f,      shearY, 0f,
            shearX,  1f,     0f,
            0f,      0f,     1f);
    }

   
    public static Matrix3 Compose(in Matrix3 first, in Matrix3 second)
    {
        EnsureFinite(first, nameof(first));
        EnsureFinite(second, nameof(second));

        return first * second;
    }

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

        public static Vector2 TransformPoint(in Matrix3 matrix, Vector2 point)
        {
            EnsureFinite(point, nameof(point));

            Vector3 transformed = Vector3.TransformRow(new Vector3(point.X, point.Y, 1f), matrix);
            return new Vector2(transformed.X, transformed.Y);
        }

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
