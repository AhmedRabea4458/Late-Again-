namespace LateAgain;

/// <summary>
/// Manages the current <see cref="GameState"/> and enforces valid state transitions.
/// </summary>
public sealed class GameStateManager
{
    private bool _isTransitioning;

    /// <summary>
    /// Raised after a valid state transition completes (<c>previousState, newState</c>).
    /// </summary>
    public event System.Action<GameState, GameState>? StateChanged;

    /// <summary>
    /// Raised when a round is restarted via <see cref="RestartGame"/>.
    /// </summary>
    public event System.Action? RoundRestarted;

    /// <summary>
    /// Gets the current game state. Initializes to <see cref="GameState.MainMenu"/>.
    /// </summary>
    public GameState CurrentState { get; private set; } = GameState.MainMenu;

    /// <summary>
    /// Gets whether gameplay updates are allowed in the current state.
    /// </summary>
    public bool IsPlaying => CurrentState == GameState.Playing;

    /// <summary>
    /// Starts the game by transitioning from <see cref="GameState.MainMenu"/> to <see cref="GameState.Playing"/>.
    /// </summary>
    public bool StartGame() => CurrentState == GameState.MainMenu && TryTransition(GameState.Playing);

    /// <summary>
    /// Pauses the game by transitioning from <see cref="GameState.Playing"/> to <see cref="GameState.Paused"/>.
    /// </summary>
    public bool PauseGame() => CurrentState == GameState.Playing && TryTransition(GameState.Paused);

    /// <summary>
    /// Resumes the game by transitioning from <see cref="GameState.Paused"/> to <see cref="GameState.Playing"/>.
    /// </summary>
    public bool ResumeGame() => CurrentState == GameState.Paused && TryTransition(GameState.Playing);

    /// <summary>
    /// Marks the game as won by transitioning from <see cref="GameState.Playing"/> to <see cref="GameState.Won"/>.
    /// </summary>
    public bool WinGame() => CurrentState == GameState.Playing && TryTransition(GameState.Won);

    /// <summary>
    /// Marks the game as lost by transitioning from <see cref="GameState.Playing"/> to <see cref="GameState.Lost"/>.
    /// </summary>
    public bool LoseGame() => CurrentState == GameState.Playing && TryTransition(GameState.Lost);

    /// <summary>
    /// Restarts the current round in <see cref="GameState.Playing"/> from any state
    /// and notifies listeners via <see cref="RoundRestarted"/>.
    /// </summary>
    public bool RestartGame()
    {
        if (_isTransitioning)
        {
            return false;
        }

        GameState previousState = CurrentState;
        _isTransitioning = true;
        try
        {
            CurrentState = GameState.Playing;
        }
        finally
        {
            _isTransitioning = false;
        }

        if (previousState != GameState.Playing)
        {
            StateChanged?.Invoke(previousState, GameState.Playing);
        }

        RoundRestarted?.Invoke();
        return true;
    }

    /// <summary>
    /// Attempts to transition from the current state to <paramref name="nextState"/>.
    /// Returns <see langword="false"/> without mutating state if the transition is invalid or already in progress.
    /// </summary>
    public bool TryTransition(GameState nextState)
    {
        if (_isTransitioning || CurrentState == nextState || !IsValidTransition(CurrentState, nextState))
        {
            return false;
        }

        GameState previousState = CurrentState;
        _isTransitioning = true;
        try
        {
            CurrentState = nextState;
        }
        finally
        {
            _isTransitioning = false;
        }

        StateChanged?.Invoke(previousState, nextState);
        return true;
    }

    private static bool IsValidTransition(GameState currentState, GameState nextState) =>
        (currentState, nextState) switch
        {
            (GameState.MainMenu, GameState.Playing) => true,
            (GameState.Playing, GameState.Paused) => true,
            (GameState.Paused, GameState.Playing) => true,
            (GameState.Playing, GameState.Won) => true,
            (GameState.Playing, GameState.Lost) => true,
            _ => false
        };
}
