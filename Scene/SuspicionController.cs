using System;

namespace LateAgain.Scene;

/// <summary>
/// Manages the suspicion meter value (0–100), crouch detection modifier,
/// suspicion recovery when undetected, and the single-shot lose trigger (M4-10, M4-11, M4-12, M4-14).
/// </summary>
public sealed class SuspicionController : IUpdatable
{
    public const float MinSuspicion = 0f;
    public const float MaxSuspicion = 100f;

    public const float DefaultStandingAccumulationRate = 30f;
    public const float DefaultCrouchingAccumulationRate = 12f;
    public const float DefaultRecoveryRate = 6f;
    public const float DefaultRecoveryGraceDuration = 0.75f;

    private readonly PlayerController _playerController;
    private readonly TeacherController _teacherController;
    private readonly GameStateManager? _gameStateManager;
    private float _timeSinceLastDetected;

    /// <summary>
    /// Gets the current suspicion value clamped to <c>[0, 100]</c> (exposed for future HUD integration).
    /// </summary>
    public float Suspicion { get; private set; }

    /// <summary>
    /// Gets the maximum suspicion value reached during the current round (M5-14).
    /// </summary>
    public float MaxSuspicionReached { get; private set; }

    /// <summary>
    /// Gets the current suspicion normalized to <c>[0, 1]</c>.
    /// </summary>
    public float NormalizedSuspicion => Suspicion / MaxSuspicion;

    /// <summary>
    /// Gets or sets the suspicion gain per second while detected and standing (M4-10).
    /// </summary>
    public float StandingAccumulationRate { get; set; } = DefaultStandingAccumulationRate;

    /// <summary>
    /// Gets or sets the reduced suspicion gain per second while detected and crouching (M4-11).
    /// </summary>
    public float CrouchingAccumulationRate { get; set; } = DefaultCrouchingAccumulationRate;

    /// <summary>
    /// Gets or sets the suspicion decay per second while not detected (M4-12).
    /// </summary>
    public float RecoveryRate { get; set; } = DefaultRecoveryRate;

    /// <summary>
    /// Gets or sets the brief grace period (in seconds) after leaving sight before suspicion starts decaying.
    /// </summary>
    public float RecoveryGraceDuration { get; set; } = DefaultRecoveryGraceDuration;

    /// <summary>
    /// Gets whether the lose state trigger has already fired for the current round (M4-14).
    /// </summary>
    public bool HasTriggeredLoss { get; private set; }

    public SuspicionController(
        PlayerController playerController,
        TeacherController teacherController,
        GameStateManager? gameStateManager = null)
    {
        ArgumentNullException.ThrowIfNull(playerController);
        ArgumentNullException.ThrowIfNull(teacherController);

        _playerController = playerController;
        _teacherController = teacherController;
        _gameStateManager = gameStateManager;
    }

    /// <summary>
    /// Advances suspicion accumulation or recovery by <paramref name="deltaTime"/> seconds
    /// and triggers <see cref="GameState.Lost"/> once when suspicion reaches <see cref="MaxSuspicion"/>.
    /// </summary>
    public void Update(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime <= 0f)
        {
            return;
        }

        if (_gameStateManager is not null && !_gameStateManager.IsPlaying)
        {
            return;
        }

        bool isDetected = _teacherController.CanSeePlayer(_playerController.Position);

        if (isDetected)
        {
            _timeSinceLastDetected = 0f;
            float rawRate = _playerController.IsCrouching
                ? CrouchingAccumulationRate
                : StandingAccumulationRate;
            float rate = float.IsFinite(rawRate) ? MathF.Max(0f, rawRate) : 0f;

            Suspicion = Math.Clamp(Suspicion + (rate * deltaTime), MinSuspicion, MaxSuspicion);
            if (Suspicion > MaxSuspicionReached)
            {
                MaxSuspicionReached = Suspicion;
            }
        }
        else
        {
            _timeSinceLastDetected += deltaTime;
            float grace = float.IsFinite(RecoveryGraceDuration) ? MathF.Max(0f, RecoveryGraceDuration) : 0f;
            if (_timeSinceLastDetected >= grace)
            {
                float rate = float.IsFinite(RecoveryRate) ? MathF.Max(0f, RecoveryRate) : 0f;
                Suspicion = Math.Clamp(Suspicion - (rate * deltaTime), MinSuspicion, MaxSuspicion);
            }
        }

        if (!HasTriggeredLoss && Suspicion >= MaxSuspicion)
        {
            HasTriggeredLoss = true;
            _gameStateManager?.LoseGame();
        }
    }

    /// <summary>
    /// Resets suspicion and <see cref="MaxSuspicionReached"/> back to <see cref="MinSuspicion"/>
    /// and clears the lose-trigger flag for a new round.
    /// </summary>
    public void Reset()
    {
        Suspicion = MinSuspicion;
        MaxSuspicionReached = MinSuspicion;
        HasTriggeredLoss = false;
        _timeSinceLastDetected = 0f;
    }
}
