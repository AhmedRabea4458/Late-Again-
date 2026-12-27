using System;
using System.Collections.Generic;
using OpenTK.Mathematics;

namespace LateAgain.Scene;

/// <summary>
/// Immutable snapshot of a completed round's scoring inputs and calculated score (M5-14).
/// </summary>
public readonly record struct RoundScoreResult(
    int FinalScore,
    float CompletionTimeSeconds,
    float MaxSuspicionReached,
    int PaperThrowsUsed,
    bool IsWin);

/// <summary>
/// Centralized, deterministic round score calculator (M5-14).
/// </summary>
/// <remarks>
/// <para>
/// <b>Scoring Formula:</b>
/// <c>rawScore = BaseScore + (isWin ? WinBonus : 0) - (completionTimeSeconds * TimePenaltyPerSecond) - (maxSuspicionReached * SuspicionPenaltyPerPoint) - (paperThrowsUsed * ThrowPenaltyPerThrow)</c>
/// </para>
/// <para>
/// The final integer score is rounded away from zero and clamped to at least <see cref="MinimumScore"/> (0)
/// so invalid or negative scores cannot occur.
/// </para>
/// </remarks>
public sealed class ScoreCalculator
{
    /// <summary>Base points awarded before round bonus and penalties.</summary>
    public const float DefaultBaseScore = 1000f;

    /// <summary>Bonus points awarded when the round ends in <see cref="GameState.Won"/>.</summary>
    public const float DefaultWinBonus = 500f;

    /// <summary>Points deducted per second of round completion time.</summary>
    public const float DefaultTimePenaltyPerSecond = 10f;

    /// <summary>Points deducted per unit of peak suspicion reached (0–100).</summary>
    public const float DefaultSuspicionPenaltyPerPoint = 5f;

    /// <summary>Points deducted per paper throw used during the round.</summary>
    public const float DefaultThrowPenaltyPerThrow = 50f;

    /// <summary>Minimum allowed final score.</summary>
    public const int MinimumScore = 0;

    private float _baseScore = DefaultBaseScore;
    private float _winBonus = DefaultWinBonus;
    private float _timePenaltyPerSecond = DefaultTimePenaltyPerSecond;
    private float _suspicionPenaltyPerPoint = DefaultSuspicionPenaltyPerPoint;
    private float _throwPenaltyPerThrow = DefaultThrowPenaltyPerThrow;

    public float BaseScore
    {
        get => _baseScore;
        set => _baseScore = ValidateNonNegativeFinite(value, nameof(BaseScore));
    }

    public float WinBonus
    {
        get => _winBonus;
        set => _winBonus = ValidateNonNegativeFinite(value, nameof(WinBonus));
    }

    public float TimePenaltyPerSecond
    {
        get => _timePenaltyPerSecond;
        set => _timePenaltyPerSecond = ValidateNonNegativeFinite(value, nameof(TimePenaltyPerSecond));
    }

    public float SuspicionPenaltyPerPoint
    {
        get => _suspicionPenaltyPerPoint;
        set => _suspicionPenaltyPerPoint = ValidateNonNegativeFinite(value, nameof(SuspicionPenaltyPerPoint));
    }

    public float ThrowPenaltyPerThrow
    {
        get => _throwPenaltyPerThrow;
        set => _throwPenaltyPerThrow = ValidateNonNegativeFinite(value, nameof(ThrowPenaltyPerThrow));
    }

    /// <summary>
    /// Gets whether the final score has already been calculated for the current round.
    /// </summary>
    public bool HasFinalScore { get; private set; }

    /// <summary>
    /// Gets the stored final score for the result screen, or <see langword="null"/> if the round has not ended.
    /// </summary>
    public int? FinalScore => LastResult?.FinalScore;

    /// <summary>
    /// Gets the full stored score breakdown for the current/completed round, if calculated.
    /// </summary>
    public RoundScoreResult? LastResult { get; private set; }

    /// <summary>
    /// Deterministically calculates a non-negative score from the supplied round statistics.
    /// </summary>
    public int Calculate(
        float completionTimeSeconds,
        float maxSuspicionReached,
        int paperThrowsUsed,
        bool isWin)
    {
        float safeTime = SanitizeTime(completionTimeSeconds);
        float safeSuspicion = SanitizeSuspicion(maxSuspicionReached);
        int safeThrows = Math.Max(0, paperThrowsUsed);

        float rawScore =
            _baseScore +
            (isWin ? _winBonus : 0f) -
            (safeTime * _timePenaltyPerSecond) -
            (safeSuspicion * _suspicionPenaltyPerPoint) -
            (safeThrows * _throwPenaltyPerThrow);

        if (!float.IsFinite(rawScore))
        {
            return MinimumScore;
        }

        int roundedScore = (int)MathF.Round(rawScore, MidpointRounding.AwayFromZero);
        return Math.Max(MinimumScore, roundedScore);
    }

    /// <summary>
    /// Calculates and stores the round's final score exactly once. Subsequent calls for the same round
    /// return <see langword="false"/> and preserve the already-calculated <see cref="LastResult"/>.
    /// </summary>
    public bool TryFinalizeRound(
        float completionTimeSeconds,
        float maxSuspicionReached,
        int paperThrowsUsed,
        bool isWin,
        out RoundScoreResult result)
    {
        if (HasFinalScore && LastResult is { } existing)
        {
            result = existing;
            return false;
        }

        float safeTime = SanitizeTime(completionTimeSeconds);
        float safeSuspicion = SanitizeSuspicion(maxSuspicionReached);
        int safeThrows = Math.Max(0, paperThrowsUsed);
        int score = Calculate(safeTime, safeSuspicion, safeThrows, isWin);

        result = new RoundScoreResult(score, safeTime, safeSuspicion, safeThrows, isWin);
        LastResult = result;
        HasFinalScore = true;
        return true;
    }

    /// <summary>
    /// Clears the stored final score so a new round can compute its score cleanly.
    /// </summary>
    public void Reset()
    {
        HasFinalScore = false;
        LastResult = null;
    }

    private static float SanitizeTime(float completionTimeSeconds) =>
        float.IsFinite(completionTimeSeconds) ? MathF.Max(0f, completionTimeSeconds) : 0f;

    private static float SanitizeSuspicion(float maxSuspicionReached) =>
        float.IsFinite(maxSuspicionReached)
            ? Math.Clamp(maxSuspicionReached, SuspicionController.MinSuspicion, SuspicionController.MaxSuspicion)
            : SuspicionController.MaxSuspicion;

    private static float ValidateNonNegativeFinite(float value, string paramName)
    {
        if (!float.IsFinite(value) || value < 0f)
        {
            throw new ArgumentOutOfRangeException(paramName, "Scoring configuration values must be finite and non-negative.");
        }

        return value;
    }

    /// <summary>
    /// Isolated, OpenGL-free verification suite covering M5-09, M5-11, M5-13, and M5-14.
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

        var stateMgr = new GameStateManager();
        var input = new PlayerInputController();
        var collision = new CollisionService();
        var player = new PlayerController(input, collision);
        var teacher = new TeacherController();
        var suspicion = new SuspicionController(player, teacher, stateMgr);
        var throwCtrl = new PaperThrowController(
            input,
            player,
            teacher,
            collision,
            gameStateManager: stateMgr,
            startingPaperCount: 2);
        var timer = new GameplayTimer(stateMgr);
        var scorer = new ScoreCalculator();

        // Timer must not advance in MainMenu.
        timer.Update(1.0f);
        Check(timer.ElapsedSeconds == 0f, "Timer_IgnoredInMainMenu", $"elapsed={timer.ElapsedSeconds}");

        // Start game -> Playing.
        Check(stateMgr.StartGame(), "State_StartGame", $"state={stateMgr.CurrentState}");
        timer.Update(1.5f);
        Check(MathF.Abs(timer.ElapsedSeconds - 1.5f) < Tol, "Timer_AdvancesWhilePlaying", $"elapsed={timer.ElapsedSeconds}");

        // Zero-length throw must not consume paper.
        bool zeroThrow = throwCtrl.TryLaunchToward(player.Position);
        Check(!zeroThrow && throwCtrl.RemainingPaperCount == 2 && throwCtrl.ThrowsUsed == 0,
            "Paper_ZeroLengthDoesNotConsume", $"rem={throwCtrl.RemainingPaperCount}, used={throwCtrl.ThrowsUsed}");

        // Valid throw #1 consumes 1 paper.
        Vector2 target = new(0.05f, 0.68f);
        Check(throwCtrl.TryLaunchToward(target) && throwCtrl.RemainingPaperCount == 1 && throwCtrl.ThrowsUsed == 1,
            "Paper_FirstThrowConsumesOne", $"rem={throwCtrl.RemainingPaperCount}, used={throwCtrl.ThrowsUsed}");

        // Pause freezes timer and blocks throws without consuming remaining paper.
        Check(stateMgr.PauseGame(), "Pause_FromPlaying", $"state={stateMgr.CurrentState}");
        timer.Update(2.0f);
        Check(MathF.Abs(timer.ElapsedSeconds - 1.5f) < Tol, "Timer_StoppedWhilePaused", $"elapsed={timer.ElapsedSeconds}");
        throwCtrl.Projectile.Deactivate();
        Check(!throwCtrl.TryLaunchToward(target) && throwCtrl.RemainingPaperCount == 1,
            "Paper_ThrowBlockedWhilePaused", $"rem={throwCtrl.RemainingPaperCount}");

        // Resume continues timer from preserved state and allows throw #2, then blocks throw #3.
        Check(stateMgr.ResumeGame(), "Resume_FromPaused", $"state={stateMgr.CurrentState}");
        timer.Update(0.5f);
        Check(MathF.Abs(timer.ElapsedSeconds - 2.0f) < Tol, "Timer_ResumesFromPreservedTime", $"elapsed={timer.ElapsedSeconds}");
        Check(throwCtrl.TryLaunchToward(target) && throwCtrl.RemainingPaperCount == 0 && throwCtrl.ThrowsUsed == 2,
            "Paper_SecondThrowDepletesSupply", $"rem={throwCtrl.RemainingPaperCount}, used={throwCtrl.ThrowsUsed}");
        throwCtrl.Projectile.Deactivate();
        Check(!throwCtrl.TryLaunchToward(target) && throwCtrl.RemainingPaperCount == 0 && throwCtrl.ThrowsUsed == 2,
            "Paper_ThirdThrowBlockedAtZero", $"rem={throwCtrl.RemainingPaperCount}, used={throwCtrl.ThrowsUsed}");

        // Win flow: pause must not affect Won; timer stops; score calculates once and deterministically.
        Check(stateMgr.WinGame(), "Win_FromPlaying", $"state={stateMgr.CurrentState}");
        Check(!stateMgr.PauseGame() && stateMgr.CurrentState == GameState.Won,
            "Pause_DoesNotAffectWon", $"state={stateMgr.CurrentState}");
        timer.Update(3.0f);
        Check(MathF.Abs(timer.ElapsedSeconds - 2.0f) < Tol, "Timer_StoppedWhenWon", $"elapsed={timer.ElapsedSeconds}");

        int expectedWinScore = scorer.Calculate(timer.ElapsedSeconds, 25f, throwCtrl.ThrowsUsed, isWin: true);
        int repeatedWinScore = scorer.Calculate(timer.ElapsedSeconds, 25f, throwCtrl.ThrowsUsed, isWin: true);
        Check(expectedWinScore == repeatedWinScore && expectedWinScore == 1255,
            "Score_DeterministicWin", $"score={expectedWinScore}, repeated={repeatedWinScore}");

        bool finalizedFirst = scorer.TryFinalizeRound(timer.ElapsedSeconds, 25f, throwCtrl.ThrowsUsed, isWin: true, out RoundScoreResult firstResult);
        bool finalizedSecond = scorer.TryFinalizeRound(99f, 99f, 5, isWin: false, out RoundScoreResult secondResult);
        Check(finalizedFirst && !finalizedSecond && firstResult.FinalScore == secondResult.FinalScore,
            "Score_CalculatedOncePerRound", $"first={finalizedFirst}/{firstResult.FinalScore}, second={finalizedSecond}/{secondResult.FinalScore}");

        // Extreme penalties clamp to 0 (non-negative) and loss omits win bonus.
        int clampedScore = scorer.Calculate(500f, 100f, 10, isWin: false);
        int lossScore = scorer.Calculate(20f, 100f, 3, isWin: false);
        Check(clampedScore == MinimumScore && lossScore == 150,
            "Score_NonNegativeAndLoss", $"clamped={clampedScore}, loss={lossScore}");

        // Restart resets all round systems cleanly.
        stateMgr.RestartGame();
        player.Reset();
        teacher.Reset();
        suspicion.Reset();
        throwCtrl.Reset();
        timer.Reset();
        scorer.Reset();
        Check(stateMgr.IsPlaying && throwCtrl.RemainingPaperCount == 2 && throwCtrl.ThrowsUsed == 0 &&
              timer.ElapsedSeconds == 0f && !scorer.HasFinalScore && suspicion.MaxSuspicionReached == 0f,
            "Restart_ResetsAllSystems", "State was not fully reset.");

        if (failures.Count > 0)
        {
            throw new InvalidOperationException(
                $"ScoreCalculator/Gameplay self-checks failed ({failures.Count}):\n - " +
                string.Join("\n - ", failures));
        }
    }
}
