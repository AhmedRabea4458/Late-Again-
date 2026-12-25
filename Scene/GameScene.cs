using System;
using System.Collections.Generic;
using OpenTK.Mathematics;
using LateAgain.Graphics;

namespace LateAgain.Scene;

/// <summary>
/// Shared internal vertex-list builder for multi-part 2D scene meshes using <see cref="PositionColorLayout"/>.
/// </summary>
internal static class SceneMeshBuilder
{
    public static void AppendQuad(
        List<float> vertices,
        float minX,
        float minY,
        float maxX,
        float maxY,
        Vector3 color) =>
        AppendQuad(vertices, minX, minY, maxX, maxY, color, color);

    public static void AppendQuad(
        List<float> vertices,
        float minX,
        float minY,
        float maxX,
        float maxY,
        Vector3 bottomColor,
        Vector3 topColor)
    {
        // Triangle 1: bottom-left -> bottom-right -> top-right
        PositionColorLayout.AppendVertex(vertices, minX, minY, bottomColor);
        PositionColorLayout.AppendVertex(vertices, maxX, minY, bottomColor);
        PositionColorLayout.AppendVertex(vertices, maxX, maxY, topColor);

        // Triangle 2: bottom-left -> top-right -> top-left
        PositionColorLayout.AppendVertex(vertices, minX, minY, bottomColor);
        PositionColorLayout.AppendVertex(vertices, maxX, maxY, topColor);
        PositionColorLayout.AppendVertex(vertices, minX, maxY, topColor);
    }

    public static void AppendTriangle(
        List<float> vertices,
        Vector2 a,
        Vector2 b,
        Vector2 c,
        Vector3 color)
    {
        PositionColorLayout.AppendVertex(vertices, a.X, a.Y, color);
        PositionColorLayout.AppendVertex(vertices, b.X, b.Y, color);
        PositionColorLayout.AppendVertex(vertices, c.X, c.Y, color);
    }

    public static void AppendLine(
        List<float> vertices,
        Vector2 start,
        Vector2 end,
        Vector3 color)
    {
        PositionColorLayout.AppendVertex(vertices, start.X, start.Y, color);
        PositionColorLayout.AppendVertex(vertices, end.X, end.Y, color);
    }

    public static void AppendRectOutline(
        List<float> vertices,
        float minX,
        float minY,
        float maxX,
        float maxY,
        Vector3 color)
    {
        Vector2 bl = new(minX, minY);
        Vector2 br = new(maxX, minY);
        Vector2 tr = new(maxX, maxY);
        Vector2 tl = new(minX, maxY);

        AppendLine(vertices, bl, br, color);
        AppendLine(vertices, br, tr, color);
        AppendLine(vertices, tr, tl, color);
        AppendLine(vertices, tl, bl, color);
    }

    public static Geometry CreateGeometry(List<float> vertices)
    {
        float[] data = vertices.ToArray();
        return new Geometry(
            data,
            PositionColorLayout.GetVertexCount(data),
            PositionColorLayout.Attributes);
    }
}

/// <summary>
/// Organizes classroom scene objects, updates registered time-dependent animations via <see cref="IUpdatable"/>,
/// and renders all layers in an explicit back-to-front order without mutating gameplay state (M3-08).
/// </summary>
public sealed class GameScene : IUpdatable, IDisposable
{
    public const string ModelUniformName = "uModel";

    private readonly ClassroomBackgroundRenderer _backgroundRenderer;
    private readonly WindowCloudRenderer _windowCloudRenderer;
    private readonly WallClockRenderer _wallClockRenderer;
    private readonly TargetChairBeaconRenderer _targetBeaconRenderer;
    private readonly DeskRenderer _deskRenderer;
    private readonly ChairRenderer _chairRenderer;
    private readonly PlayerRenderer _playerRenderer;
    private readonly TeacherRenderer _teacherRenderer;
    private readonly CollisionService _collisionService;
    private readonly PlayerInputController _playerInput;
    private readonly PlayerController _playerController;
    private readonly TeacherController _teacherController;
    private readonly SuspicionController _suspicionController;
    private readonly PaperProjectile _paperProjectile;
    private readonly PaperThrowController _paperThrowController;
    private readonly PaperProjectileRenderer _paperProjectileRenderer;
    private readonly GameStateManager? _gameStateManager;
    private readonly GameplayTimer _gameplayTimer;
    private readonly ScoreCalculator _scoreCalculator;
    private readonly WinConditionController _winConditionController;

    private readonly List<IUpdatable> _updatables = new();
    private bool _disposed;

    /// <summary>
    /// Gets whether all OpenGL renderers owned by this scene have been disposed (M6-08).
    /// </summary>
    public bool IsDisposed => _disposed;

    public PlayerInputController PlayerInput => _playerInput;
    public PlayerController PlayerController => _playerController;
    public TeacherController TeacherController => _teacherController;
    public SuspicionController SuspicionController => _suspicionController;
    public PaperProjectile PaperProjectile => _paperProjectile;
    public PaperThrowController PaperThrowController => _paperThrowController;
    public GameplayTimer GameplayTimer => _gameplayTimer;
    public ScoreCalculator ScoreCalculator => _scoreCalculator;
    public WinConditionController WinConditionController => _winConditionController;
    public float Suspicion => _suspicionController.Suspicion;
    public float MaxSuspicionReached => _suspicionController.MaxSuspicionReached;
    public int RemainingPaperCount => _paperThrowController.RemainingPaperCount;
    public int StartingPaperCount => _paperThrowController.StartingPaperCount;
    public int PaperThrowsUsed => _paperThrowController.ThrowsUsed;
    public float ElapsedGameplayTimeSeconds => _gameplayTimer.ElapsedSeconds;
    public int? FinalScore => _scoreCalculator.FinalScore;
    public bool HasFinalScore => _scoreCalculator.HasFinalScore;
    public RoundScoreResult? LastScoreResult => _scoreCalculator.LastResult;

    public Vector2 PlayerPosition
    {
        get => _playerController.Position;
        set => _playerController.Position = value;
    }

    public Vector2 PlayerFacingDirection => _playerController.FacingDirection;

    public float PlayerFacingSign
    {
        get => _playerController.FacingSign;
        set => _playerController.FacingSign = value;
    }

    /// <summary>
    /// Gets whether the player is currently crouching (exposed for rendering and future teacher detection).
    /// </summary>
    public bool IsPlayerCrouching => _playerController.IsCrouching;

    public Vector2 TeacherPosition
    {
        get => _teacherController.Position;
        set => _teacherController.Position = value;
    }

    public Vector2 TeacherFacingDirection
    {
        get => _teacherController.FacingDirection;
        set => _teacherController.SetFacingDirection(value);
    }

    public TeacherState TeacherCurrentState => _teacherController.CurrentState;
    public Vector2 TeacherVisionDirection => _teacherController.VisionDirection;
    public float TeacherMaxVisionRange => _teacherController.MaxVisionRange;
    public bool IsPlayerVisibleToTeacher => _teacherController.CanSeePlayer(PlayerPosition);

    public IReadOnlyList<DeskPlacement> Desks => ClassroomLayout.Desks;
    public IReadOnlyList<ChairPlacement> Chairs => ClassroomLayout.Chairs;
    public ChairPlacement TargetChair => ClassroomLayout.TargetChair;

    public GameScene(
        PlayerInputController? playerInput = null,
        CollisionService? collisionService = null,
        GameStateManager? gameStateManager = null)
    {
        _gameStateManager = gameStateManager;
        _collisionService = collisionService ?? new CollisionService();
        _playerInput = playerInput ?? new PlayerInputController();
        _playerController = new PlayerController(_playerInput, _collisionService);
        _teacherController = new TeacherController();
        _suspicionController = new SuspicionController(_playerController, _teacherController, gameStateManager);
        _paperProjectile = new PaperProjectile();
        _paperThrowController = new PaperThrowController(
            _playerInput,
            _playerController,
            _teacherController,
            _collisionService,
            _paperProjectile,
            gameStateManager);
        _gameplayTimer = new GameplayTimer(gameStateManager);
        _scoreCalculator = new ScoreCalculator();
        _winConditionController = new WinConditionController(_playerController, _collisionService, gameStateManager);

        try
        {
            _backgroundRenderer = new ClassroomBackgroundRenderer();
            _windowCloudRenderer = new WindowCloudRenderer(ClassroomLayout.WindowCloudAnchor);
            _wallClockRenderer = new WallClockRenderer(ClassroomLayout.WallClockPosition);
            _targetBeaconRenderer = new TargetChairBeaconRenderer(ClassroomLayout.TargetChair.Position);
            _deskRenderer = new DeskRenderer();
            _chairRenderer = new ChairRenderer();
            _playerRenderer = new PlayerRenderer();
            _teacherRenderer = new TeacherRenderer();
            _paperProjectileRenderer = new PaperProjectileRenderer();

            // M2-05 / M4 / M5: animated scene objects, timer, player, paper thrower, teacher, and suspicion updated via IUpdatable.
            // GameplayTimer is registered before SuspicionController so a frame that triggers loss includes that frame's deltaTime.
            RegisterUpdatable(_windowCloudRenderer);
            RegisterUpdatable(_wallClockRenderer);
            RegisterUpdatable(_targetBeaconRenderer);
            RegisterUpdatable(_gameplayTimer);
            RegisterUpdatable(_playerController);
            RegisterUpdatable(_winConditionController);
            RegisterUpdatable(_paperThrowController);
            RegisterUpdatable(_teacherController);
            RegisterUpdatable(_suspicionController);

            if (_gameStateManager is not null)
            {
                _gameStateManager.StateChanged += OnGameStateChanged;
                _gameStateManager.RoundRestarted += ResetRound;
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void RegisterUpdatable(IUpdatable updatable)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(updatable);

        if (!_updatables.Contains(updatable))
        {
            _updatables.Add(updatable);
        }
    }

    public bool UnregisterUpdatable(IUpdatable updatable)
    {
        ArgumentNullException.ThrowIfNull(updatable);
        return _updatables.Remove(updatable);
    }

    /// <summary>
    /// Advances all registered time-dependent scene animations by <paramref name="deltaTime"/> seconds
    /// while gameplay is active (<see cref="GameState.Playing"/>).
    /// </summary>
    public void Update(float deltaTime)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_gameStateManager is not null && !_gameStateManager.IsPlaying)
        {
            return;
        }

        if (deltaTime <= 0f)
        {
            return;
        }

        for (int i = 0; i < _updatables.Count; i++)
        {
            _updatables[i].Update(deltaTime);
        }
    }

    /// <summary>
    /// Resets all round gameplay state, paper inventory, suspicion, timer, and final score (M5-09, M5-13, M5-14).
    /// </summary>
    public void ResetRound()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _playerInput.Clear();
        _playerController.Reset();
        _teacherController.Reset();
        _suspicionController.Reset();
        _paperThrowController.Reset();
        _gameplayTimer.Reset();
        _scoreCalculator.Reset();
        _winConditionController.Reset();
    }

    /// <summary>
    /// Calculates and stores the final score once when the round ends (M5-14).
    /// </summary>
    public bool TryFinalizeRoundScore(bool isWin) =>
        _scoreCalculator.TryFinalizeRound(
            _gameplayTimer.ElapsedSeconds,
            _suspicionController.MaxSuspicionReached,
            _paperThrowController.ThrowsUsed,
            isWin,
            out _);

    private void OnGameStateChanged(GameState previousState, GameState newState)
    {
        if (previousState == GameState.MainMenu && newState == GameState.Playing)
        {
            ResetRound();
            return;
        }

        if (newState == GameState.Paused)
        {
            _playerInput.Clear();
            _paperThrowController.ClearInputLatch();
            return;
        }

        if (newState is GameState.Won or GameState.Lost)
        {
            _playerInput.Clear();
            _paperThrowController.ClearInputLatch();
            TryFinalizeRoundScore(isWin: newState == GameState.Won);
        }
    }

    /// <summary>
    /// Renders the classroom scene in back-to-front painter's order without modifying scene state.
    /// </summary>
    public void Render(ShaderProgram shader)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader);

        // Layer 1: Static classroom wall, floor, door, blackboard, and window sky pane.
        _backgroundRenderer.RenderBackdrop(shader);

        // Layer 2: Exterior cloud drifting across the window sky, then window frame mullions over it.
        _windowCloudRenderer.Render(shader);
        _backgroundRenderer.RenderWindowFrameOverlay(shader);

        // Layer 3: Animated wall clock mounted on the back wall.
        _wallClockRenderer.Render(shader);

        // Layer 4: Pulsing floor highlight ring beneath the empty target chair.
        _targetBeaconRenderer.RenderFloorRing(shader);

        // Layer 5: Classroom furniture ordered back-to-front (teacher desk, Row 1 desks/chairs, Row 2 desks/chairs).
        RenderFurnitureLayer(shader);

        // Layer 6: Characters ordered back-to-front by world Y (larger Y is farther toward the back wall).
        if (TeacherPosition.Y >= PlayerPosition.Y)
        {
            _teacherRenderer.Render(shader, TeacherPosition, TeacherFacingDirection);
            _playerRenderer.Render(shader, PlayerPosition, PlayerFacingSign, isCrouching: IsPlayerCrouching);
        }
        else
        {
            _playerRenderer.Render(shader, PlayerPosition, PlayerFacingSign, isCrouching: IsPlayerCrouching);
            _teacherRenderer.Render(shader, TeacherPosition, TeacherFacingDirection);
        }

        // Layer 7: Active airborne paper projectile (rendered above furniture and characters).
        _paperProjectileRenderer.Render(shader, _paperProjectile);

        // Layer 8: Foreground floating chevron bobbing above the empty target chair.
        _targetBeaconRenderer.RenderFloatingChevron(shader);
    }

    private void RenderFurnitureLayer(ShaderProgram shader)
    {
        IReadOnlyList<DeskPlacement> desks = ClassroomLayout.Desks;
        IReadOnlyList<ChairPlacement> chairs = ClassroomLayout.Chairs;

        // Teacher desk at the front of the room (Y = 0.23).
        _deskRenderer.Render(shader, desks[0].Position, desks[0].Size, desks[0].IsTeacherDesk);

        // Front student row: desks (Y = -0.02) then chairs (Y = -0.17).
        for (int i = 1; i <= 3; i++)
        {
            _deskRenderer.Render(shader, desks[i].Position, desks[i].Size, desks[i].IsTeacherDesk);
        }
        for (int i = 0; i < 3; i++)
        {
            _chairRenderer.Render(shader, chairs[i].Position, chairs[i].Size, chairs[i].IsTarget);
        }

        // Back student row: desks (Y = -0.48) then chairs (Y = -0.63, including target chair).
        for (int i = 4; i <= 6; i++)
        {
            _deskRenderer.Render(shader, desks[i].Position, desks[i].Size, desks[i].IsTeacherDesk);
        }
        for (int i = 3; i < 6; i++)
        {
            _chairRenderer.Render(shader, chairs[i].Position, chairs[i].Size, chairs[i].IsTarget);
        }
    }

    /// <summary>
    /// Verifies that screen-to-world mouse mapping and throw-aiming direction remain consistent across
    /// arbitrary window resizes and handle zero/minimized client dimensions safely without OpenGL errors (M6-07).
    /// </summary>
    public static void VerifyResizeAlignment()
    {
        const float Tol = 1e-4f;
        Vector2i[] testSizes =
        {
            new(ClassroomLayout.DefaultWindowWidth, ClassroomLayout.DefaultWindowHeight),
            new(1280, 720),
            new(1920, 1080),
            new(800, 600),
            new(640, 900)
        };

        Vector2[] landmarkWorldPoints =
        {
            Vector2.Zero,
            ClassroomLayout.PlayerStartPosition,
            ClassroomLayout.TeacherStartPosition,
            ClassroomLayout.TargetChair.Position,
            ClassroomLayout.BlackboardBounds.Center,
            new(-1f, 1f),
            new(1f, -1f)
        };

        Vector2 referenceAim = PaperThrowController.CalculateThrowDirection(
            ClassroomLayout.PlayerStartPosition,
            ClassroomLayout.BlackboardBounds.Center);

        foreach (Vector2i size in testSizes)
        {
            foreach (Vector2 expectedWorld in landmarkWorldPoints)
            {
                Vector2 pixel = ClassroomLayout.WorldToScreen(expectedWorld, size);
                bool ok = ClassroomLayout.TryScreenToWorld(pixel, size, out Vector2 actualWorld);
                if (!ok || (actualWorld - expectedWorld).Length > Tol)
                {
                    throw new InvalidOperationException(
                        $"Resize alignment mismatch at {size}: expected {expectedWorld}, got {actualWorld}.");
                }
            }

            Vector2 boardPixel = ClassroomLayout.WorldToScreen(ClassroomLayout.BlackboardBounds.Center, size);
            Vector2 boardWorldAfterResize = ClassroomLayout.ScreenToWorld(boardPixel, size);
            Vector2 resizedAim = PaperThrowController.CalculateThrowDirection(
                ClassroomLayout.PlayerStartPosition,
                boardWorldAfterResize);

            if ((resizedAim - referenceAim).Length > Tol)
            {
                throw new InvalidOperationException(
                    $"Mouse aiming direction drifted after resize to {size}: expected {referenceAim}, got {resizedAim}.");
            }
        }

        // Minimized / zero-sized window check.
        if (ClassroomLayout.TryScreenToWorld(new Vector2(200f, 150f), Vector2i.Zero, out Vector2 minimizedWorld) ||
            minimizedWorld != Vector2.Zero)
        {
            throw new InvalidOperationException("Minimized (0x0) client size must be rejected safely.");
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_gameStateManager is not null)
        {
            _gameStateManager.StateChanged -= OnGameStateChanged;
            _gameStateManager.RoundRestarted -= ResetRound;
        }

        _updatables.Clear();

        _backgroundRenderer?.Dispose();
        _windowCloudRenderer?.Dispose();
        _wallClockRenderer?.Dispose();
        _targetBeaconRenderer?.Dispose();
        _deskRenderer?.Dispose();
        _chairRenderer?.Dispose();
        _playerRenderer?.Dispose();
        _teacherRenderer?.Dispose();
        _paperProjectileRenderer?.Dispose();
    }
}
