using System;
using OpenTK.Mathematics;

namespace LateAgain.Scene;

/// <summary>
/// Pure, rendering-independent geometric visibility check between the teacher and the player (M4-09).
/// </summary>
public static class PlayerVisibilityDetector
{
    /// <summary>
    /// Default dot-product threshold (<c>0.0</c>) representing the teacher's forward half-plane.
    /// </summary>
    public const float DefaultMinDirectionDot = 0.0f;

    private const float ZeroLengthEpsilonSq = 1e-12f;

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="playerPosition"/> is within
    /// <paramref name="maxVisionRange"/> and inside the teacher's forward viewing direction.
    /// </summary>
    /// <remarks>
    /// Safely returns <see langword="false"/> for zero-length direction vectors, non-positive ranges,
    /// or non-finite inputs. Does not depend on OpenGL or rendering state.
    /// </remarks>
    public static bool IsPlayerVisible(
        Vector2 teacherPosition,
        Vector2 playerPosition,
        Vector2 teacherVisionDirection,
        float maxVisionRange,
        float minDirectionDot = DefaultMinDirectionDot)
    {
        if (!IsFinite(teacherPosition) ||
            !IsFinite(playerPosition) ||
            !IsFinite(teacherVisionDirection) ||
            !float.IsFinite(maxVisionRange) ||
            !float.IsFinite(minDirectionDot))
        {
            return false;
        }

        if (maxVisionRange <= 0f)
        {
            return false;
        }

        float visionLengthSq = teacherVisionDirection.LengthSquared;
        if (visionLengthSq <= ZeroLengthEpsilonSq)
        {
            return false;
        }

        Vector2 toPlayer = playerPosition - teacherPosition;
        float distanceSq = toPlayer.LengthSquared;
        float maxRangeSq = maxVisionRange * maxVisionRange;

        if (distanceSq > maxRangeSq)
        {
            return false;
        }

        // Exact overlap inside valid range is considered visible.
        if (distanceSq <= ZeroLengthEpsilonSq)
        {
            return true;
        }

        Vector2 normalizedVision = teacherVisionDirection / MathF.Sqrt(visionLengthSq);
        Vector2 normalizedToPlayer = toPlayer / MathF.Sqrt(distanceSq);
        float dot = Vector2.Dot(normalizedVision, normalizedToPlayer);

        return dot > minDirectionDot;
    }

    private static bool IsFinite(Vector2 vector) =>
        float.IsFinite(vector.X) && float.IsFinite(vector.Y);
}
