using System;
using OpenTK.Mathematics;

namespace LateAgain.Scene;

/// <summary>
/// Immutable event payload created when a paper projectile impacts a valid classroom surface
/// or obstacle, notifying the teacher to investigate the impact location (M5-07).
/// </summary>
public readonly record struct DistractionEvent
{
    /// <summary>
    /// Default investigation duration in seconds when an impact occurs.
    /// </summary>
    public const float DefaultDurationSeconds = TeacherController.DefaultDistractionDuration;

    /// <summary>
    /// Gets the world-space location where the paper projectile impacted.
    /// </summary>
    public Vector2 ImpactPosition { get; }

    /// <summary>
    /// Gets how long (in seconds) the distraction investigation should last.
    /// </summary>
    public float DurationSeconds { get; }

    /// <summary>
    /// Gets the logical identifier of the classroom obstacle or surface that was hit.
    /// </summary>
    public string TargetId { get; }

    public DistractionEvent(
        Vector2 impactPosition,
        float durationSeconds = DefaultDurationSeconds,
        string targetId = "")
    {
        if (!float.IsFinite(impactPosition.X) || !float.IsFinite(impactPosition.Y))
        {
            throw new ArgumentException("Impact position must contain finite coordinates.", nameof(impactPosition));
        }

        if (!float.IsFinite(durationSeconds) || durationSeconds <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(durationSeconds),
                "Distraction duration must be a positive finite value in seconds.");
        }

        ImpactPosition = impactPosition;
        DurationSeconds = durationSeconds;
        TargetId = targetId ?? string.Empty;
    }
}
