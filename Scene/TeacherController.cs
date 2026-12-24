using System;
using System.Collections.Generic;
using OpenTK.Mathematics;

namespace LateAgain.Scene;

/// <summary>
/// Controls the teacher behavior state machine, timed teaching/scanning cycles,
/// distraction interruption/recovery, and rendering-independent vision data (M4-05 to M4-08).
/// </summary>
public sealed class TeacherController : IUpdatable
{
    public const float DefaultTeachingDuration = 3.0f;
    public const float DefaultScanningDuration = 4.0f;
    public const float DefaultDistractionDuration = 2.5f;
    public const float DefaultMaxVisionRange = 1.1f;

    private const float ZeroLengthEpsilonSq = 1e-12f;

    private static readonly Vector2[] DefaultScanningDirections =
    {
        new Vector2(-0.85f, -0.52f).Normalized(), // Scan front-left
        new Vector2( 0.00f, -1.00f),              // Scan center
        new Vector2( 0.85f, -0.52f).Normalized()  // Scan front-right
    };

    private Vector2[] _scanningDirections;
    private TeacherState _resumeState = TeacherState.Teaching;
    private float _resumeElapsedTime;
    private bool _restoringFromDistraction;
    private Vector2 _distractionTarget;

    /// <summary>
    /// Gets the teacher's current behavior state (M4-05).
    /// </summary>
    public TeacherState CurrentState { get; private set; }

    /// <summary>
    /// Gets the elapsed time in seconds spent in <see cref="CurrentState"/>.
    /// </summary>
    public float StateElapsedTime { get; private set; }

    /// <summary>
    /// Gets or sets the world-space position held during <see cref="TeacherState.Teaching"/> (M4-06).
    /// </summary>
    public Vector2 TeachingPosition { get; set; } = ClassroomLayout.TeacherStartPosition;

    /// <summary>
    /// Gets or sets the facing direction used during <see cref="TeacherState.Teaching"/> (M4-06).
    /// </summary>
    public Vector2 TeachingFacingDirection { get; set; } = ClassroomLayout.TeacherInitialFacing;

    /// <summary>
    /// Gets or sets the duration in seconds of the <see cref="TeacherState.Teaching"/> state (M4-06).
    /// </summary>
    public float TeachingDuration { get; set; } = DefaultTeachingDuration;

    /// <summary>
    /// Gets or sets the duration in seconds of the <see cref="TeacherState.Scanning"/> state (M4-07).
    /// </summary>
    public float ScanningDuration { get; set; } = DefaultScanningDuration;

    /// <summary>
    /// Gets or sets the duration in seconds of the <see cref="TeacherState.InvestigatingDistraction"/> state (M4-05).
    /// </summary>
    public float DistractionDuration { get; set; } = DefaultDistractionDuration;

    /// <summary>
    /// Gets the sequence of normalized directions swept during <see cref="TeacherState.Scanning"/> (M4-07).
    /// </summary>
    public IReadOnlyList<Vector2> ScanningDirections => _scanningDirections;

    /// <summary>
    /// Gets or sets the teacher's current world-space position.
    /// </summary>
    public Vector2 Position { get; set; }

    /// <summary>
    /// Gets the teacher's current facing direction vector (synchronized with <see cref="VisionDirection"/>).
    /// </summary>
    public Vector2 FacingDirection { get; private set; } = Vector2.UnitX;

    /// <summary>
    /// Gets the teacher's current normalized vision direction vector (M4-08).
    /// </summary>
    public Vector2 VisionDirection { get; private set; } = Vector2.UnitX;

    /// <summary>
    /// Gets or sets the teacher's maximum vision range in world units (M4-08).
    /// </summary>
    public float MaxVisionRange { get; set; } = DefaultMaxVisionRange;

    public TeacherController(IReadOnlyList<Vector2>? scanningDirections = null)
    {
        _scanningDirections = CopyValidDirections(scanningDirections ?? DefaultScanningDirections);
        CurrentState = TeacherState.Teaching;
        EnterState(TeacherState.Teaching);
    }

    /// <summary>
    /// Replaces the scanning direction sequence with a validated copy of <paramref name="directions"/>.
    /// </summary>
    public void SetScanningDirections(IReadOnlyList<Vector2> directions)
    {
        _scanningDirections = CopyValidDirections(directions);
        if (CurrentState == TeacherState.Scanning)
        {
            UpdateScanningDirection();
        }
    }

    /// <summary>
    /// Updates both <see cref="FacingDirection"/> and <see cref="VisionDirection"/> when given a non-zero vector.
    /// </summary>
    public void SetFacingDirection(Vector2 direction)
    {
        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y))
        {
            return;
        }

        float lengthSq = direction.LengthSquared;
        if (lengthSq <= ZeroLengthEpsilonSq)
        {
            return;
        }

        Vector2 normalized = direction / MathF.Sqrt(lengthSq);
        FacingDirection = normalized;
        VisionDirection = normalized;
    }

    /// <summary>
    /// Interrupts the normal Teaching/Scanning cycle to investigate a distraction at <paramref name="distractionPosition"/>.
    /// Restores the interrupted state and elapsed timer once <see cref="DistractionDuration"/> expires (M4-05).
    /// </summary>
    public void TriggerDistraction(Vector2 distractionPosition)
    {
        if (!float.IsFinite(distractionPosition.X) || !float.IsFinite(distractionPosition.Y))
        {
            return;
        }

        if (CurrentState != TeacherState.InvestigatingDistraction)
        {
            _resumeState = CurrentState;
            _resumeElapsedTime = StateElapsedTime;
        }

        _distractionTarget = distractionPosition;

        if (CurrentState == TeacherState.InvestigatingDistraction)
        {
            StateElapsedTime = 0f;
            SetFacingDirection(_distractionTarget - Position);
            return;
        }

        TransitionTo(TeacherState.InvestigatingDistraction);
    }

    /// <summary>
    /// Advances the active teacher behavior state by <paramref name="deltaTime"/> seconds.
    /// </summary>
    public void Update(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime <= 0f)
        {
            return;
        }

        UpdateState(CurrentState, deltaTime);
    }

    /// <summary>
    /// Evaluates whether the player at <paramref name="playerPosition"/> is currently visible to the teacher (M4-08, M4-09).
    /// </summary>
    public bool CanSeePlayer(Vector2 playerPosition, float minDirectionDot = PlayerVisibilityDetector.DefaultMinDirectionDot) =>
        PlayerVisibilityDetector.IsPlayerVisible(
            Position,
            playerPosition,
            VisionDirection,
            MaxVisionRange,
            minDirectionDot);

    private void TransitionTo(TeacherState nextState)
    {
        if (CurrentState == nextState)
        {
            return;
        }

        ExitState(CurrentState);
        CurrentState = nextState;
        EnterState(nextState);
    }

    private void EnterState(TeacherState state)
    {
        StateElapsedTime = _restoringFromDistraction ? _resumeElapsedTime : 0f;
        _restoringFromDistraction = false;

        switch (state)
        {
            case TeacherState.Teaching:
                Position = TeachingPosition;
                SetFacingDirection(TeachingFacingDirection);
                break;

            case TeacherState.Scanning:
                UpdateScanningDirection();
                break;

            case TeacherState.InvestigatingDistraction:
                SetFacingDirection(_distractionTarget - Position);
                break;
        }
    }

    private void UpdateState(TeacherState state, float deltaTime)
    {
        switch (state)
        {
            case TeacherState.Teaching:
                Position = TeachingPosition;
                StateElapsedTime += deltaTime;
                if (TeachingDuration <= 0f || StateElapsedTime >= TeachingDuration)
                {
                    TransitionTo(TeacherState.Scanning);
                }
                break;

            case TeacherState.Scanning:
                StateElapsedTime += deltaTime;
                UpdateScanningDirection();
                if (ScanningDuration <= 0f || StateElapsedTime >= ScanningDuration)
                {
                    TransitionTo(TeacherState.Teaching);
                }
                break;

            case TeacherState.InvestigatingDistraction:
                StateElapsedTime += deltaTime;
                SetFacingDirection(_distractionTarget - Position);
                if (DistractionDuration <= 0f || StateElapsedTime >= DistractionDuration)
                {
                    _restoringFromDistraction = true;
                    TransitionTo(_resumeState);
                }
                break;
        }
    }

    private void ExitState(TeacherState state)
    {
        // Reserved for clean state-exit bookkeeping if future states add temporary flags.
        _ = state;
    }

    private void UpdateScanningDirection()
    {
        if (_scanningDirections.Length == 0)
        {
            return;
        }

        float progress = ScanningDuration > 0f
            ? Math.Clamp(StateElapsedTime / ScanningDuration, 0f, 1f)
            : 0f;

        int index = Math.Clamp((int)(progress * _scanningDirections.Length), 0, _scanningDirections.Length - 1);
        SetFacingDirection(_scanningDirections[index]);
    }

    private static Vector2[] CopyValidDirections(IReadOnlyList<Vector2> directions)
    {
        ArgumentNullException.ThrowIfNull(directions);

        var result = new List<Vector2>(directions.Count);
        for (int i = 0; i < directions.Count; i++)
        {
            Vector2 dir = directions[i];
            if (!float.IsFinite(dir.X) || !float.IsFinite(dir.Y))
            {
                continue;
            }

            float lengthSq = dir.LengthSquared;
            if (lengthSq > ZeroLengthEpsilonSq)
            {
                result.Add(dir / MathF.Sqrt(lengthSq));
            }
        }

        if (result.Count == 0)
        {
            throw new ArgumentException("At least one non-zero finite scanning direction is required.", nameof(directions));
        }

        return result.ToArray();
    }
}
