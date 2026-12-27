using System;
using OpenTK.Mathematics;

namespace LateAgain.Scene;

/// <summary>
/// Represents a throwable crumpled paper ball projectile with independent position, normalized
/// movement direction, speed, active lifecycle state, and reuse reset support (M5-01).
/// </summary>
/// <remarks>
/// Keeps projectile state and lifecycle strictly separate from rendering (<see cref="PaperProjectileRenderer"/>),
/// input aiming/launching (M5-03, M5-04), per-frame movement integration (M5-05), and impact handling (M5-06).
/// </remarks>
public sealed class PaperProjectile
{
    /// <summary>
    /// Default paper projectile travel speed in classroom world units per second.
    /// </summary>
    public const float DefaultSpeed = 1.35f;

    /// <summary>
    /// Default visual and collision radius in vertical classroom world units.
    /// </summary>
    public const float DefaultRadius = 0.018f;

    private const float MinDirectionLengthSquared = 1e-8f;

    private readonly float _defaultSpeed;

    /// <summary>
    /// Gets or sets the current world-space center position of the projectile.
    /// </summary>
    public Vector2 Position { get; set; }

    /// <summary>
    /// Gets the normalized world-space movement direction vector, or <see cref="Vector2.Zero"/> when inactive/reset.
    /// </summary>
    public Vector2 Direction { get; private set; }

    /// <summary>
    /// Gets the configured movement speed in classroom world units per second.
    /// </summary>
    public float Speed { get; private set; }

    /// <summary>
    /// Gets the projectile's world-space velocity vector (<c>Direction * Speed</c> while active, otherwise <see cref="Vector2.Zero"/>).
    /// </summary>
    public Vector2 Velocity => IsActive ? Direction * Speed : Vector2.Zero;

    /// <summary>
    /// Gets the projectile's radius in classroom world units.
    /// </summary>
    public float Radius { get; }

    /// <summary>
    /// Gets whether the projectile is currently active in flight.
    /// </summary>
    public bool IsActive { get; private set; }

    /// <summary>
    /// Gets the world-space axis-aligned bounding box of the projectile at its current <see cref="Position"/>,
    /// accounting for the default classroom viewport aspect scale on X.
    /// </summary>
    public AxisAlignedBox Bounds
    {
        get
        {
            Vector2 halfExtents = new(Radius * ClassroomLayout.AspectScaleX, Radius);
            return new AxisAlignedBox(Position - halfExtents, Position + halfExtents);
        }
    }

    /// <summary>
    /// Initializes a new inactive <see cref="PaperProjectile"/> ready to be activated and reused.
    /// </summary>
    /// <param name="defaultSpeed">Default movement speed in world units per second.</param>
    /// <param name="radius">Projectile radius in world units.</param>
    public PaperProjectile(float defaultSpeed = DefaultSpeed, float radius = DefaultRadius)
    {
        if (!float.IsFinite(defaultSpeed) || defaultSpeed <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(defaultSpeed),
                "Default projectile speed must be a positive finite value.");
        }

        if (!float.IsFinite(radius) || radius <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(radius),
                "Projectile radius must be a positive finite value.");
        }

        _defaultSpeed = defaultSpeed;
        Radius = radius;
        Reset();
    }

    /// <summary>
    /// Activates the projectile at <paramref name="startPosition"/> traveling along <paramref name="direction"/>
    /// using the projectile's configured default speed.
    /// </summary>
    public void Activate(Vector2 startPosition, Vector2 direction) =>
        Activate(startPosition, direction, _defaultSpeed);

    /// <summary>
    /// Activates the projectile at <paramref name="startPosition"/> traveling along <paramref name="direction"/>
    /// at <paramref name="speed"/> world units per second.
    /// </summary>
    /// <param name="startPosition">Initial world-space launch position.</param>
    /// <param name="direction">Non-zero launch direction vector (normalized automatically).</param>
    /// <param name="speed">Positive movement speed in world units per second.</param>
    public void Activate(Vector2 startPosition, Vector2 direction, float speed)
    {
        if (!float.IsFinite(startPosition.X) || !float.IsFinite(startPosition.Y))
        {
            throw new ArgumentException("Start position must contain finite coordinates.", nameof(startPosition));
        }

        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y) ||
            direction.LengthSquared < MinDirectionLengthSquared)
        {
            throw new ArgumentException("Direction must be a finite, non-zero vector.", nameof(direction));
        }

        if (!float.IsFinite(speed) || speed <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(speed), "Speed must be a positive finite value.");
        }

        Position = startPosition;
        Direction = direction.Normalized();
        Speed = speed;
        IsActive = true;
    }

    /// <summary>
    /// Attempts to activate the projectile without throwing if <paramref name="direction"/> is zero-length
    /// or any parameter is non-finite/non-positive.
    /// </summary>
    /// <returns><see langword="true"/> if the projectile was activated; otherwise, <see langword="false"/>.</returns>
    public bool TryActivate(Vector2 startPosition, Vector2 direction, float? speedOverride = null)
    {
        float targetSpeed = speedOverride ?? _defaultSpeed;

        if (!float.IsFinite(startPosition.X) || !float.IsFinite(startPosition.Y) ||
            !float.IsFinite(direction.X) || !float.IsFinite(direction.Y) ||
            direction.LengthSquared < MinDirectionLengthSquared ||
            !float.IsFinite(targetSpeed) || targetSpeed <= 0f)
        {
            return false;
        }

        Position = startPosition;
        Direction = direction.Normalized();
        Speed = targetSpeed;
        IsActive = true;
        return true;
    }

    /// <summary>
    /// Marks the projectile inactive while preserving its last <see cref="Position"/>
    /// (for example, so impact handlers can read where it landed before a full reset).
    /// </summary>
    public void Deactivate()
    {
        IsActive = false;
    }

    /// <summary>
    /// Resets the projectile to its clean inactive state so the instance can be reused across throws or rounds.
    /// </summary>
    public void Reset()
    {
        Position = Vector2.Zero;
        Direction = Vector2.Zero;
        Speed = _defaultSpeed;
        IsActive = false;
    }
}
