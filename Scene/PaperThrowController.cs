using System;
using System.Collections.Generic;
using OpenTK.Mathematics;

namespace LateAgain.Scene;

/// <summary>
/// Coordinates paper-ball aiming, Left-Click launching during <see cref="GameState.Playing"/>,
/// frame-rate independent projectile flight, first-hit classroom impact detection, and
/// <see cref="DistractionEvent"/> dispatch to <see cref="TeacherController"/> (M5-03 through M5-07).
/// </summary>
public sealed class PaperThrowController : IUpdatable
{
    /// <summary>
    /// Default number of paper balls available at the start of each round (M5-09).
    /// </summary>
    public const int DefaultStartingPaperCount = 5;

    private const float ZeroDirectionEpsilonSq = 1e-8f;
    private const float MinSubStepDistance = 0.005f;

    // Outer classroom walls enclosing the playable floor and back wall fixtures.
    private static readonly AxisAlignedBox ClassroomPerimeterImpactBounds = new(
        new Vector2(ClassroomLayout.PlayableBounds.Min.X, ClassroomLayout.PlayableBounds.Min.Y),
        new Vector2(ClassroomLayout.PlayableBounds.Max.X, ClassroomLayout.BlackboardBounds.Max.Y));

    private readonly PlayerInputController _input;
    private readonly PlayerController _playerController;
    private readonly TeacherController _teacherController;
    private readonly GameStateManager? _gameStateManager;
    private readonly ObstacleBounds[] _impactTargets;

    private int _startingPaperCount;
    private bool _leftClickHoldLatch;
    private bool _impactTriggeredForActiveThrow;

    /// <summary>
    /// Gets the managed reusable paper projectile instance (M5-01).
    /// </summary>
    public PaperProjectile Projectile { get; }

    /// <summary>
    /// Gets or sets the configurable starting paper supply for each round (M5-09).
    /// Updating this value applies immediately on the next <see cref="Reset"/>.
    /// </summary>
    public int StartingPaperCount
    {
        get => _startingPaperCount;
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(StartingPaperCount), "Starting paper count cannot be negative.");
            }

            _startingPaperCount = value;
        }
    }

    /// <summary>
    /// Gets the remaining number of paper throws available in the current round (M5-09).
    /// </summary>
    public int RemainingPaperCount { get; private set; }

    /// <summary>
    /// Gets the total number of valid paper throws consumed during the current round (M5-09, M5-14).
    /// </summary>
    public int ThrowsUsed { get; private set; }

    /// <summary>
    /// Gets whether at least one paper ball remains available to throw (M5-09).
    /// </summary>
    public bool HasPaperRemaining => RemainingPaperCount > 0;

    /// <summary>
    /// Gets or sets the projectile launch speed in classroom world units per second (M5-04).
    /// </summary>
    public float ThrowSpeed { get; set; } = PaperProjectile.DefaultSpeed;

    /// <summary>
    /// Gets or sets the duration (in seconds) assigned to emitted <see cref="DistractionEvent"/> payloads (M5-07).
    /// </summary>
    public float DistractionDuration { get; set; } = DistractionEvent.DefaultDurationSeconds;

    /// <summary>
    /// Gets the read-only list of valid interior classroom impact targets (furniture and wall fixtures) (M5-06).
    /// </summary>
    public IReadOnlyList<ObstacleBounds> ImpactTargets => _impactTargets;

    /// <summary>
    /// Gets the most recent <see cref="DistractionEvent"/> produced by a valid paper impact, if any.
    /// </summary>
    public DistractionEvent? LastDistractionEvent { get; private set; }

    /// <summary>
    /// Gets the total number of impact events recorded across throws (at most one per launched projectile).
    /// </summary>
    public int TotalImpactsRecorded { get; private set; }

    /// <summary>
    /// Raised once whenever a paper projectile is validly launched (M5-04).
    /// </summary>
    public event Action? ProjectileLaunched;

    /// <summary>
    /// Raised once whenever an active paper projectile hits a valid classroom surface or obstacle (M5-07).
    /// </summary>
    public event Action<DistractionEvent>? DistractionCreated;

    public PaperThrowController(
        PlayerInputController input,
        PlayerController playerController,
        TeacherController teacherController,
        CollisionService collisionService,
        PaperProjectile? projectile = null,
        GameStateManager? gameStateManager = null,
        int startingPaperCount = DefaultStartingPaperCount)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(playerController);
        ArgumentNullException.ThrowIfNull(teacherController);
        ArgumentNullException.ThrowIfNull(collisionService);

        if (startingPaperCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startingPaperCount), "Starting paper count cannot be negative.");
        }

        _input = input;
        _playerController = playerController;
        _teacherController = teacherController;
        _gameStateManager = gameStateManager;
        _startingPaperCount = startingPaperCount;
        RemainingPaperCount = startingPaperCount;
        Projectile = projectile ?? new PaperProjectile();
        _impactTargets = BuildImpactTargets(collisionService.Obstacles);
    }

    /// <summary>
    /// Calculates the normalized throw direction from <paramref name="playerWorldPosition"/> toward
    /// <paramref name="mouseWorldPosition"/>, returning <see langword="false"/> safely for zero-length
    /// or non-finite vectors (M5-03).
    /// </summary>
    public static bool TryCalculateThrowDirection(
        Vector2 playerWorldPosition,
        Vector2 mouseWorldPosition,
        out Vector2 normalizedDirection)
    {
        if (!float.IsFinite(playerWorldPosition.X) || !float.IsFinite(playerWorldPosition.Y) ||
            !float.IsFinite(mouseWorldPosition.X) || !float.IsFinite(mouseWorldPosition.Y))
        {
            normalizedDirection = Vector2.Zero;
            return false;
        }

        Vector2 delta = mouseWorldPosition - playerWorldPosition;
        float lengthSq = delta.LengthSquared;

        if (!float.IsFinite(lengthSq) || lengthSq <= ZeroDirectionEpsilonSq)
        {
            normalizedDirection = Vector2.Zero;
            return false;
        }

        normalizedDirection = delta / MathF.Sqrt(lengthSq);
        return true;
    }

    /// <summary>
    /// Calculates the normalized throw direction from <paramref name="playerWorldPosition"/> toward
    /// <paramref name="mouseWorldPosition"/>, returning <see cref="Vector2.Zero"/> when zero-length or invalid (M5-03).
    /// </summary>
    public static Vector2 CalculateThrowDirection(
        Vector2 playerWorldPosition,
        Vector2 mouseWorldPosition) =>
        TryCalculateThrowDirection(playerWorldPosition, mouseWorldPosition, out Vector2 direction)
            ? direction
            : Vector2.Zero;

    /// <summary>
    /// Processes Left-Click throw input during <see cref="GameState.Playing"/> and advances any active
    /// paper projectile using <paramref name="deltaTime"/> seconds (M5-04, M5-05, M5-06, M5-07).
    /// </summary>
    public void Update(float deltaTime)
    {
        // M5-04: ignore throw input and updates outside Playing state.
        if (_gameStateManager is not null && !_gameStateManager.IsPlaying)
        {
            _leftClickHoldLatch = false;
            return;
        }

        // Single-shot edge latch prevents one held click from spawning repeated projectiles.
        bool isFreshLeftClick = _input.IsLeftClickPressed && !_leftClickHoldLatch;
        _leftClickHoldLatch = _input.IsLeftClickHeld && (_leftClickHoldLatch || _input.IsLeftClickPressed);

        if (isFreshLeftClick && !Projectile.IsActive && RemainingPaperCount > 0 && _input.HasValidMouseWorldPosition)
        {
            if (TryLaunchToward(_input.MouseWorldPosition))
            {
                // Keep projectile at exact player launch position on the launch frame (M5-04).
                return;
            }
        }

        if (!Projectile.IsActive)
        {
            return;
        }

        if (!float.IsFinite(deltaTime) || deltaTime <= 0f)
        {
            return;
        }

        AdvanceActiveProjectile(deltaTime);
    }

    /// <summary>
    /// Attempts to launch the paper projectile from the player's current position toward
    /// <paramref name="targetWorldPosition"/> when in <see cref="GameState.Playing"/> and no projectile is active.
    /// </summary>
    public bool TryLaunchToward(Vector2 targetWorldPosition)
    {
        if (_gameStateManager is not null && !_gameStateManager.IsPlaying)
        {
            return false;
        }

        if (Projectile.IsActive || RemainingPaperCount <= 0)
        {
            return false;
        }

        if (!float.IsFinite(ThrowSpeed) || ThrowSpeed <= 0f)
        {
            return false;
        }

        Vector2 startPosition = _playerController.Position;
        if (!TryCalculateThrowDirection(startPosition, targetWorldPosition, out Vector2 direction))
        {
            return false;
        }

        if (!Projectile.TryActivate(startPosition, direction, ThrowSpeed))
        {
            return false;
        }

        RemainingPaperCount--;
        ThrowsUsed++;
        _impactTriggeredForActiveThrow = false;
        ProjectileLaunched?.Invoke();
        return true;
    }

    /// <summary>
    /// Clears any held-click edge latch (for example, when pausing gameplay).
    /// </summary>
    public void ClearInputLatch()
    {
        _leftClickHoldLatch = false;
    }

    /// <summary>
    /// Resets paper inventory, throw statistics, impact history, and the projectile for a new round (M5-09).
    /// </summary>
    public void Reset()
    {
        RemainingPaperCount = _startingPaperCount;
        ThrowsUsed = 0;
        TotalImpactsRecorded = 0;
        LastDistractionEvent = null;
        _leftClickHoldLatch = false;
        _impactTriggeredForActiveThrow = false;
        Projectile.Reset();
    }

    /// <summary>
    /// Updates <see cref="StartingPaperCount"/> and resets paper inventory for a new round (M5-09).
    /// </summary>
    public void Reset(int startingPaperCount)
    {
        StartingPaperCount = startingPaperCount;
        Reset();
    }

    private void AdvanceActiveProjectile(float deltaTime)
    {
        float totalDistance = Projectile.Speed * deltaTime;
        if (!float.IsFinite(totalDistance) || totalDistance <= 0f)
        {
            return;
        }

        // Sub-step motion so high-delta frames cannot tunnel past the first valid obstacle along the path.
        float maxStepDistance = MathF.Max(MinSubStepDistance, Projectile.Radius * 0.5f);
        int steps = Math.Max(1, (int)MathF.Ceiling(totalDistance / maxStepDistance));
        float stepDeltaTime = deltaTime / steps;

        for (int step = 0; step < steps; step++)
        {
            if (!Projectile.IsActive)
            {
                break;
            }

            Projectile.Position += Projectile.Direction * (Projectile.Speed * stepDeltaTime);

            if (TryDetectFirstImpact(Projectile.Position, Projectile.Bounds, out Vector2 impactPosition, out string targetId))
            {
                HandleImpactOnce(impactPosition, targetId);
                break;
            }
        }
    }

    private bool TryDetectFirstImpact(
        Vector2 center,
        AxisAlignedBox projectileBounds,
        out Vector2 impactPosition,
        out string targetId)
    {
        // 1. Check solid classroom furniture and back-wall fixtures (blackboard, window, door).
        for (int i = 0; i < _impactTargets.Length; i++)
        {
            ObstacleBounds target = _impactTargets[i];
            if (projectileBounds.Intersects(target.Bounds))
            {
                impactPosition = ClampPointToBox(center, target.Bounds);
                targetId = target.Id;
                return true;
            }
        }

        // 2. Check outer classroom walls enclosing the room so missed throws still smack a wall surface.
        if (projectileBounds.Min.X <= ClassroomPerimeterImpactBounds.Min.X)
        {
            impactPosition = new Vector2(
                ClassroomPerimeterImpactBounds.Min.X,
                Math.Clamp(center.Y, ClassroomPerimeterImpactBounds.Min.Y, ClassroomPerimeterImpactBounds.Max.Y));
            targetId = "Wall_Left";
            return true;
        }

        if (projectileBounds.Max.X >= ClassroomPerimeterImpactBounds.Max.X)
        {
            impactPosition = new Vector2(
                ClassroomPerimeterImpactBounds.Max.X,
                Math.Clamp(center.Y, ClassroomPerimeterImpactBounds.Min.Y, ClassroomPerimeterImpactBounds.Max.Y));
            targetId = "Wall_Right";
            return true;
        }

        if (projectileBounds.Min.Y <= ClassroomPerimeterImpactBounds.Min.Y)
        {
            impactPosition = new Vector2(
                Math.Clamp(center.X, ClassroomPerimeterImpactBounds.Min.X, ClassroomPerimeterImpactBounds.Max.X),
                ClassroomPerimeterImpactBounds.Min.Y);
            targetId = "Wall_Bottom";
            return true;
        }

        if (projectileBounds.Max.Y >= ClassroomPerimeterImpactBounds.Max.Y)
        {
            impactPosition = new Vector2(
                Math.Clamp(center.X, ClassroomPerimeterImpactBounds.Min.X, ClassroomPerimeterImpactBounds.Max.X),
                ClassroomPerimeterImpactBounds.Max.Y);
            targetId = "Wall_Top";
            return true;
        }

        impactPosition = default;
        targetId = string.Empty;
        return false;
    }

    private void HandleImpactOnce(Vector2 impactPosition, string targetId)
    {
        if (_impactTriggeredForActiveThrow || !Projectile.IsActive)
        {
            return;
        }

        _impactTriggeredForActiveThrow = true;
        Projectile.Position = impactPosition;
        Projectile.Deactivate();

        float resolvedDuration = float.IsFinite(DistractionDuration) && DistractionDuration > 0f
            ? DistractionDuration
            : DistractionEvent.DefaultDurationSeconds;

        var distractionEvent = new DistractionEvent(impactPosition, resolvedDuration, targetId);
        LastDistractionEvent = distractionEvent;
        TotalImpactsRecorded++;

        _teacherController.ReceiveDistraction(distractionEvent);
        DistractionCreated?.Invoke(distractionEvent);
    }

    private static Vector2 ClampPointToBox(Vector2 point, AxisAlignedBox box) =>
        new(
            Math.Clamp(point.X, box.Min.X, box.Max.X),
            Math.Clamp(point.Y, box.Min.Y, box.Max.Y));

    private static ObstacleBounds[] BuildImpactTargets(IReadOnlyList<ObstacleBounds> solidObstacles)
    {
        var targets = new List<ObstacleBounds>(solidObstacles.Count + 3);
        for (int i = 0; i < solidObstacles.Count; i++)
        {
            targets.Add(solidObstacles[i]);
        }

        targets.Add(new ObstacleBounds("Blackboard", ClassroomLayout.BlackboardBounds));
        targets.Add(new ObstacleBounds("ClassroomWindow", ClassroomLayout.WindowBounds));
        targets.Add(new ObstacleBounds("ClassroomDoor", ClassroomLayout.DoorBounds));

        return targets.ToArray();
    }

    /// <summary>
    /// Isolated, OpenGL-free verification suite for M5-03 through M5-08.
    /// </summary>
    public static void RunSelfChecks()
    {
        const float Tol = 1e-4f;
        var failures = new List<string>();

        void Check(bool condition, string name, string detail)
        {
            if (!condition)
            {
                failures.Add($"{name}: {detail}");
            }
        }

        // 1. M5-03: Normalized direction & zero-length safety.
        bool okDir = TryCalculateThrowDirection(new Vector2(-0.5f, 0.0f), new Vector2(0.5f, 0.0f), out Vector2 unitRight);
        Check(okDir && MathF.Abs(unitRight.X - 1f) < Tol && MathF.Abs(unitRight.Y) < Tol, "Aim_NormalizedRight", $"got {unitRight}");

        bool zeroSafe = TryCalculateThrowDirection(new Vector2(0.2f, -0.1f), new Vector2(0.2f, -0.1f), out Vector2 zeroOut);
        Check(!zeroSafe && zeroOut == Vector2.Zero, "Aim_ZeroLengthSafe", $"ok={zeroSafe}, dir={zeroOut}");

        // 2. M5-04: State gating & single-click latch.
        var stateMgr = new GameStateManager(); // Starts in MainMenu
        var input = new PlayerInputController();
        var collision = new CollisionService();
        var player = new PlayerController(input, collision) { Position = new Vector2(-0.75f, 0.20f) };
        var teacher = new TeacherController();
        var throwCtrl = new PaperThrowController(input, player, teacher, collision, gameStateManager: stateMgr);

        Vector2i viewport = new(1000, 600);
        Vector2 boardScreen = ClassroomLayout.WorldToScreen(new Vector2(0.05f, 0.68f), viewport);

        // Click in MainMenu must be ignored.
        input.SetState(Vector2.Zero, false, boardScreen, viewport, isLeftClickHeld: true, isLeftClickPressed: true);
        throwCtrl.Update(0.016f);
        Check(!throwCtrl.Projectile.IsActive, "Launch_IgnoredOutsidePlaying", "Projectile launched in MainMenu");

        // Transition to Playing and click once -> launches at player position.
        stateMgr.StartGame();
        input.SetState(Vector2.Zero, false, boardScreen, viewport, isLeftClickHeld: true, isLeftClickPressed: true);
        throwCtrl.Update(0.016f);
        Check(throwCtrl.Projectile.IsActive && (throwCtrl.Projectile.Position - player.Position).Length < Tol,
            "Launch_StartsAtPlayer", $"active={throwCtrl.Projectile.IsActive}, pos={throwCtrl.Projectile.Position}");

        // 3. M5-05 / M5-06 / M5-07 / M5-08: DeltaTime flight -> single impact -> Teacher investigates & resumes.
        teacher.Update(1.0f); // Teaching elapsed = 1.0s
        int eventsObserved = 0;
        throwCtrl.DistractionCreated += _ => eventsObserved++;

        for (int frame = 0; frame < 120 && throwCtrl.Projectile.IsActive; frame++)
        {
            input.SetState(Vector2.Zero, false, boardScreen, viewport, isLeftClickHeld: false, isLeftClickPressed: false);
            throwCtrl.Update(1f / 60f);
        }

        Check(!throwCtrl.Projectile.IsActive, "Impact_DeactivatesProjectile", "Projectile still active after flight");
        Check(eventsObserved == 1 && throwCtrl.TotalImpactsRecorded == 1, "Impact_SingleEvent", $"events={eventsObserved}");
        Check(teacher.CurrentState == TeacherState.InvestigatingDistraction, "Teacher_EntersInvestigating", $"state={teacher.CurrentState}");

        // Repeated distraction while already investigating must not corrupt _resumeState.
        teacher.Update(0.5f);
        teacher.ReceiveDistraction(new DistractionEvent(new Vector2(-0.55f, 0.65f), durationSeconds: 1.5f, "ClassroomWindow"));
        Check(teacher.CurrentState == TeacherState.InvestigatingDistraction && teacher.StateElapsedTime < Tol,
            "Teacher_RepeatedDistractionResetsTimer", $"state={teacher.CurrentState}, t={teacher.StateElapsedTime}");

        teacher.Update(1.6f); // Exceeds 1.5s investigation duration -> returns to Teaching!
        Check(teacher.CurrentState == TeacherState.Teaching, "Teacher_ResumesNormalCycle", $"state={teacher.CurrentState}");

        if (failures.Count > 0)
        {
            throw new InvalidOperationException(
                $"PaperThrowController self-checks failed ({failures.Count}):\n - " +
                string.Join("\n - ", failures));
        }
    }
}
