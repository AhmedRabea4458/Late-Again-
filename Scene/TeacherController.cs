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
    public const float DefaultInvestigationMoveSpeed = 0.18f;
    public const float DefaultTurnSpeedRadians = 4.5f;

    private const float ZeroLengthEpsilonSq = 1e-12f;
    private const float InvestigationStopDistance = 0.08f;

    // Safe front-of-classroom walking bounds during distraction investigation (clear of Desk_Teacher at X >= 0.43).
    private static readonly AxisAlignedBox InvestigationWalkBounds =
        new(new Vector2(-0.26f, 0.18f), new Vector2(0.38f, 0.30f));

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
    private Vector2 _targetFacingDirection = ClassroomLayout.TeacherInitialFacing;
    private float _activeInvestigationDuration = DefaultDistractionDuration;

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
    /// Gets or sets the fallback duration in seconds of the <see cref="TeacherState.InvestigatingDistraction"/> state (M4-05, M5-08).
    /// </summary>
    public float DistractionDuration { get; set; } = DefaultDistractionDuration;

    /// <summary>
    /// Gets the active duration in seconds for the current distraction investigation (M5-08).
    /// </summary>
    public float ActiveInvestigationDuration => _activeInvestigationDuration;

    /// <summary>
    /// Gets the world-space impact target currently being investigated during <see cref="TeacherState.InvestigatingDistraction"/> (M5-08).
    /// </summary>
    public Vector2 InvestigationTarget => _distractionTarget;

    /// <summary>
    /// Gets or sets the speed (in world units per second) at which the teacher steps within the front teacher zone
    /// toward an investigated distraction target (M5-08).
    /// </summary>
    public float InvestigationMoveSpeed { get; set; } = DefaultInvestigationMoveSpeed;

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
    /// Gets or sets the angular turn speed in radians per second used for smooth facing transitions.
    /// </summary>
    public float TurnSpeedRadians { get; set; } = DefaultTurnSpeedRadians;

    /// <summary>
    /// Gets or sets the teacher's maximum vision range in world units (M4-08).
    /// </summary>
    public float MaxVisionRange { get; set; } = DefaultMaxVisionRange;

    /// <summary>
    /// Raised when the teacher receives a valid distraction and enters or refreshes <see cref="TeacherState.InvestigatingDistraction"/>.
    /// </summary>
    public event Action<DistractionEvent>? InvestigationAlerted;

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
        _targetFacingDirection = normalized;
    }

    private void SetTargetFacingDirection(Vector2 direction)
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

        _targetFacingDirection = direction / MathF.Sqrt(lengthSq);
    }

    private void StepFacingTowardTarget(float deltaTime)
    {
        float turnSpeed = float.IsFinite(TurnSpeedRadians) ? MathF.Max(0f, TurnSpeedRadians) : 0f;
        if (turnSpeed <= 0f)
        {
            FacingDirection = _targetFacingDirection;
            VisionDirection = _targetFacingDirection;
            return;
        }

        float currentAngle = MathF.Atan2(FacingDirection.Y, FacingDirection.X);
        float targetAngle = MathF.Atan2(_targetFacingDirection.Y, _targetFacingDirection.X);

        float diff = targetAngle - currentAngle;
        while (diff > MathF.PI) diff -= MathF.Tau;
        while (diff < -MathF.PI) diff += MathF.Tau;

        float maxStep = turnSpeed * deltaTime;
        float nextAngle = MathF.Abs(diff) <= maxStep
            ? targetAngle
            : currentAngle + MathF.Sign(diff) * maxStep;

        Vector2 nextDir = new(MathF.Cos(nextAngle), MathF.Sin(nextAngle));
        FacingDirection = nextDir;
        VisionDirection = nextDir;
    }

    private void StepPositionToward(Vector2 target, float deltaTime)
    {
        float speed = float.IsFinite(InvestigationMoveSpeed) ? MathF.Max(0f, InvestigationMoveSpeed) : 0f;
        if (speed <= 0f)
        {
            Position = target;
            return;
        }

        Vector2 toTarget = target - Position;
        float distance = toTarget.Length;
        if (!float.IsFinite(distance) || distance <= 1e-4f)
        {
            Position = target;
            return;
        }

        float maxMove = speed * deltaTime;
        Position = distance <= maxMove
            ? target
            : Position + ((toTarget / distance) * maxMove);
    }

    /// <summary>
    /// Receives a <see cref="DistractionEvent"/> from a paper impact, transitioning into
    /// <see cref="TeacherState.InvestigatingDistraction"/> for the event's configured duration
    /// and restoring the normal timed cycle once investigation completes (M5-07, M5-08).
    /// </summary>
    public void ReceiveDistraction(DistractionEvent distractionEvent)
    {
        Vector2 target = distractionEvent.ImpactPosition;
        if (!float.IsFinite(target.X) || !float.IsFinite(target.Y))
        {
            return;
        }

        float resolvedDuration = float.IsFinite(distractionEvent.DurationSeconds) && distractionEvent.DurationSeconds > 0f
            ? distractionEvent.DurationSeconds
            : (float.IsFinite(DistractionDuration) && DistractionDuration > 0f ? DistractionDuration : DefaultDistractionDuration);

        // Only snapshot the normal Teaching/Scanning state; repeated distractions while already investigating
        // update the target and restart the investigation timer without corrupting _resumeState.
        if (CurrentState is TeacherState.Teaching or TeacherState.Scanning)
        {
            _resumeState = CurrentState;
            _resumeElapsedTime = StateElapsedTime;
        }

        _distractionTarget = target;
        _activeInvestigationDuration = resolvedDuration;

        if (CurrentState == TeacherState.InvestigatingDistraction)
        {
            StateElapsedTime = 0f;
            SetTargetFacingDirection(_distractionTarget - Position);
            InvestigationAlerted?.Invoke(distractionEvent);
            return;
        }

        TransitionTo(TeacherState.InvestigatingDistraction);
        InvestigationAlerted?.Invoke(distractionEvent);
    }

    /// <summary>
    /// Interrupts the normal Teaching/Scanning cycle to investigate a distraction at <paramref name="distractionPosition"/>
    /// using <see cref="DistractionDuration"/> (M4-05, M5-08).
    /// </summary>
    public void TriggerDistraction(Vector2 distractionPosition)
    {
        if (!float.IsFinite(distractionPosition.X) || !float.IsFinite(distractionPosition.Y))
        {
            return;
        }

        float duration = float.IsFinite(DistractionDuration) && DistractionDuration > 0f
            ? DistractionDuration
            : DefaultDistractionDuration;

        ReceiveDistraction(new DistractionEvent(distractionPosition, duration));
    }

    /// <summary>
    /// Resets the teacher back to the initial <see cref="TeacherState.Teaching"/> state and position for a new round.
    /// </summary>
    public void Reset()
    {
        _restoringFromDistraction = false;
        _resumeState = TeacherState.Teaching;
        _resumeElapsedTime = 0f;
        _distractionTarget = Vector2.Zero;
        _activeInvestigationDuration = float.IsFinite(DistractionDuration) && DistractionDuration > 0f
            ? DistractionDuration
            : DefaultDistractionDuration;
        CurrentState = TeacherState.Teaching;
        EnterState(TeacherState.Teaching);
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
                SetTargetFacingDirection(TeachingFacingDirection);
                break;

            case TeacherState.Scanning:
                UpdateScanningDirection(snapImmediately: false);
                break;

            case TeacherState.InvestigatingDistraction:
                SetTargetFacingDirection(_distractionTarget - Position);
                break;
        }
    }

    private void UpdateState(TeacherState state, float deltaTime)
    {
        switch (state)
        {
            case TeacherState.Teaching:
                StepPositionToward(TeachingPosition, deltaTime);
                SetTargetFacingDirection(TeachingFacingDirection);
                StepFacingTowardTarget(deltaTime);
                StateElapsedTime += deltaTime;
                if (TeachingDuration <= 0f || StateElapsedTime >= TeachingDuration)
                {
                    TransitionTo(TeacherState.Scanning);
                }
                break;

            case TeacherState.Scanning:
                StepPositionToward(TeachingPosition, deltaTime);
                StateElapsedTime += deltaTime;
                UpdateScanningDirection(snapImmediately: false);
                StepFacingTowardTarget(deltaTime);
                if (ScanningDuration <= 0f || StateElapsedTime >= ScanningDuration)
                {
                    TransitionTo(TeacherState.Teaching);
                }
                break;

            case TeacherState.InvestigatingDistraction:
                StateElapsedTime += deltaTime;
                StepTowardDistractionTarget(deltaTime);
                SetTargetFacingDirection(_distractionTarget - Position);
                StepFacingTowardTarget(deltaTime);
                if (_activeInvestigationDuration <= 0f || StateElapsedTime >= _activeInvestigationDuration)
                {
                    _restoringFromDistraction = true;
                    TransitionTo(_resumeState);
                }
                break;
        }
    }

    private void StepTowardDistractionTarget(float deltaTime)
    {
        float speed = float.IsFinite(InvestigationMoveSpeed) ? MathF.Max(0f, InvestigationMoveSpeed) : 0f;
        if (speed <= 0f)
        {
            return;
        }

        Vector2 toTarget = _distractionTarget - Position;
        float distance = toTarget.Length;
        if (!float.IsFinite(distance) || distance <= InvestigationStopDistance)
        {
            return;
        }

        float maxMove = MathF.Min(speed * deltaTime, distance - InvestigationStopDistance);
        if (maxMove <= 0f)
        {
            return;
        }

        Vector2 proposed = Position + ((toTarget / distance) * maxMove);
        Position = new Vector2(
            Math.Clamp(proposed.X, InvestigationWalkBounds.Min.X, InvestigationWalkBounds.Max.X),
            Math.Clamp(proposed.Y, InvestigationWalkBounds.Min.Y, InvestigationWalkBounds.Max.Y));
    }

    private void ExitState(TeacherState state)
    {
        // Reserved for clean state-exit bookkeeping if future states add temporary flags.
        _ = state;
    }

    private void UpdateScanningDirection(bool snapImmediately = true)
    {
        if (_scanningDirections.Length == 0)
        {
            return;
        }

        float progress = ScanningDuration > 0f
            ? Math.Clamp(StateElapsedTime / ScanningDuration, 0f, 1f)
            : 0f;

        int index = Math.Clamp((int)(progress * _scanningDirections.Length), 0, _scanningDirections.Length - 1);
        if (snapImmediately)
        {
            SetFacingDirection(_scanningDirections[index]);
        }
        else
        {
            SetTargetFacingDirection(_scanningDirections[index]);
        }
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
