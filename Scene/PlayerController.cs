using System;
using OpenTK.Mathematics;

namespace LateAgain.Scene;

/// <summary>
/// Manages player movement, facing direction, and crouch state independently of rendering
/// (M4-02, M4-03, M4-04).
/// </summary>
public sealed class PlayerController : IUpdatable
{
    public const float DefaultMoveSpeed = 0.55f;
    public const float CrouchSpeedMultiplier = 0.6f;

    private readonly PlayerInputController _input;
    private readonly CollisionService _collisionService;

    /// <summary>
    /// Gets or sets the player's world-space center position.
    /// </summary>
    public Vector2 Position { get; set; } = ClassroomLayout.PlayerStartPosition;

    /// <summary>
    /// Gets the player's last non-zero normalized movement direction.
    /// Defaults to facing right (<c>+X</c>).
    /// </summary>
    public Vector2 FacingDirection { get; private set; } = Vector2.UnitX;

    /// <summary>
    /// Gets or sets the horizontal facing sign (<c>&gt;= 0</c> faces right, <c>&lt; 0</c> faces left).
    /// Preserved across vertical-only movement and while standing still.
    /// </summary>
    public float FacingSign { get; set; } = 1f;

    /// <summary>
    /// Gets whether the player is currently crouching. Exposed for both rendering and future detection systems.
    /// </summary>
    public bool IsCrouching { get; private set; }

    /// <summary>
    /// Gets or sets the standing movement speed in world units per second.
    /// </summary>
    public float MoveSpeed { get; set; } = DefaultMoveSpeed;

    public PlayerController(PlayerInputController input, CollisionService collisionService)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(collisionService);

        _input = input;
        _collisionService = collisionService;
    }

    /// <summary>
    /// Updates crouch state, facing direction, and collision-resolved movement using <paramref name="deltaTime"/>.
    /// </summary>
    public void Update(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime <= 0f)
        {
            return;
        }

        // M4-04: update crouch state (hold CrouchKey to crouch, release to stand).
        IsCrouching = _input.IsCrouchPressed;

        // M4-02: normalize WASD input so diagonal movement matches horizontal/vertical speed.
        Vector2 rawInput = _input.MoveInput;
        if (rawInput.LengthSquared <= 0f)
        {
            return;
        }

        Vector2 moveDirection = rawInput.Normalized();

        // M4-03: update facing direction while moving; preserve last direction when standing still.
        FacingDirection = moveDirection;
        if (MathF.Abs(moveDirection.X) > 1e-4f)
        {
            FacingSign = moveDirection.X < 0f ? -1f : 1f;
        }

        float activeSpeed = IsCrouching ? MoveSpeed * CrouchSpeedMultiplier : MoveSpeed;
        Vector2 movementDelta = moveDirection * (activeSpeed * deltaTime);

        Position = _collisionService.MovePlayer(Position, movementDelta);
    }

    /// <summary>
    /// Resets the player back to the classroom entrance starting position and initial facing/crouch state.
    /// </summary>
    public void Reset()
    {
        Position = ClassroomLayout.PlayerStartPosition;
        FacingDirection = Vector2.UnitX;
        FacingSign = 1f;
        IsCrouching = false;
    }
}
