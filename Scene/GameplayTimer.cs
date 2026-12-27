using System;

namespace LateAgain.Scene;

/// <summary>
/// Tracks elapsed round gameplay time in seconds using frame-independent <c>deltaTime</c>
/// strictly while the game is in <see cref="GameState.Playing"/> (M5-13).
/// </summary>
public sealed class GameplayTimer : IUpdatable
{
    private readonly GameStateManager? _gameStateManager;
    private double _elapsedSeconds;

    /// <summary>
    /// Gets the elapsed gameplay time in seconds for the current round.
    /// </summary>
    public float ElapsedSeconds => (float)_elapsedSeconds;

    /// <summary>
    /// Gets the high-precision elapsed gameplay time in seconds for the current round.
    /// </summary>
    public double ElapsedSecondsPrecise => _elapsedSeconds;

    /// <summary>
    /// Gets the elapsed gameplay time as a <see cref="TimeSpan"/>.
    /// </summary>
    public TimeSpan ElapsedTime => TimeSpan.FromSeconds(_elapsedSeconds);

    public GameplayTimer(GameStateManager? gameStateManager = null)
    {
        _gameStateManager = gameStateManager;
    }

    /// <summary>
    /// Advances elapsed gameplay time by <paramref name="deltaTime"/> seconds only while playing.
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

        _elapsedSeconds += deltaTime;
    }

    /// <summary>
    /// Formats <see cref="ElapsedTime"/> as <c>mm:ss</c> for HUD display.
    /// </summary>
    public string FormatElapsedTime()
    {
        int totalSeconds = (int)Math.Floor(_elapsedSeconds);
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        return $"{minutes:D2}:{seconds:D2}";
    }

    /// <summary>
    /// Resets elapsed gameplay time back to zero when starting or restarting a round.
    /// </summary>
    public void Reset()
    {
        _elapsedSeconds = 0.0;
    }
}
