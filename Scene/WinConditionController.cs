using System;

namespace LateAgain.Scene;

/// <summary>
/// Detects when the player reaches the empty target chair and triggers <see cref="GameState.Won"/>
/// exactly once per round (M5-10).
/// </summary>
public sealed class WinConditionController : IUpdatable
{
    private readonly PlayerController _playerController;
    private readonly CollisionService _collisionService;
    private readonly GameStateManager? _gameStateManager;

    /// <summary>
    /// Gets the world-space target detection area derived from <see cref="ClassroomLayout.TargetChair"/>.
    /// </summary>
    public AxisAlignedBox TargetBounds { get; }

    /// <summary>
    /// Gets whether the win state trigger has already fired for the current round.
    /// </summary>
    public bool HasTriggeredWin { get; private set; }

    public WinConditionController(
        PlayerController playerController,
        CollisionService collisionService,
        GameStateManager? gameStateManager = null,
        AxisAlignedBox? targetBounds = null)
    {
        ArgumentNullException.ThrowIfNull(playerController);
        ArgumentNullException.ThrowIfNull(collisionService);

        _playerController = playerController;
        _collisionService = collisionService;
        _gameStateManager = gameStateManager;
        TargetBounds = targetBounds ?? ClassroomLayout.TargetChair.Bounds;
    }

    /// <summary>
    /// Checks whether the player's collision bounds overlap <see cref="TargetBounds"/>
    /// and triggers <see cref="GameState.Won"/> once when reached.
    /// </summary>
    public void Update(float deltaTime)
    {
        if (HasTriggeredWin)
        {
            return;
        }

        if (_gameStateManager is not null && !_gameStateManager.IsPlaying)
        {
            return;
        }

        AxisAlignedBox playerBounds = _collisionService.GetPlayerBounds(_playerController.Position);
        if (playerBounds.Intersects(TargetBounds))
        {
            HasTriggeredWin = true;
            _gameStateManager?.WinGame();
        }
    }

    /// <summary>
    /// Clears the win-trigger flag for a new round.
    /// </summary>
    public void Reset()
    {
        HasTriggeredWin = false;
    }
}
