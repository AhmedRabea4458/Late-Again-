using System;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;
using LateAgain.Graphics;
using LateAgain.Scene;

namespace LateAgain.UI;

/// <summary>
/// High-level user action triggered from a menu, pause, or result overlay screen (M6-02, M6-04, M6-05).
/// </summary>
public enum UiAction
{
    None,
    StartGame,
    ResumeGame,
    RestartRound,
    ExitGame
}

/// <summary>
/// Renders state-driven 2D overlays and HUD elements (Main Menu, In-Game HUD + high-suspicion visual alert,
/// Pause overlay, and Win/Lose result screens) by consuming read-only <see cref="GameStateManager"/> and
/// <see cref="GameScene"/> state without duplicating or mutating gameplay logic (M6-02 through M6-06).
/// </summary>
public sealed class GameUiOverlay : IDisposable
{
    /// <summary>
    /// Suspicion threshold (0–100) above which caution styling transitions to high-danger pulsing red (M6-06).
    /// </summary>
    public const float HighSuspicionThreshold = 70f;

    /// <summary>
    /// Suspicion threshold (0–100) above which calm green transitions to caution amber (M6-06).
    /// </summary>
    public const float CautionSuspicionThreshold = 40f;

    private const float TwoPi = MathF.PI * 2f;
    private const float PulseSpeedRadians = 6.0f;

    // Interactive button rectangles in normalized UI coordinates [-1, 1] x [-1, 1].
    private static readonly AxisAlignedBox MainMenuCardBounds = new(new Vector2(-0.56f, -0.56f), new Vector2(0.56f, 0.58f));
    private static readonly AxisAlignedBox MainMenuStartButton = new(new Vector2(-0.32f, -0.18f), new Vector2(0.32f, -0.04f));
    private static readonly AxisAlignedBox MainMenuExitButton = new(new Vector2(-0.32f, -0.37f), new Vector2(0.32f, -0.23f));

    private static readonly AxisAlignedBox PauseCardBounds = new(new Vector2(-0.50f, -0.50f), new Vector2(0.50f, 0.48f));
    private static readonly AxisAlignedBox PauseResumeButton = new(new Vector2(-0.30f, -0.08f), new Vector2(0.30f, 0.05f));
    private static readonly AxisAlignedBox PauseRestartButton = new(new Vector2(-0.30f, -0.25f), new Vector2(0.30f, -0.12f));
    private static readonly AxisAlignedBox PauseExitButton = new(new Vector2(-0.30f, -0.42f), new Vector2(0.30f, -0.29f));

    private static readonly AxisAlignedBox ResultCardBounds = new(new Vector2(-0.56f, -0.56f), new Vector2(0.56f, 0.54f));
    private static readonly AxisAlignedBox ResultRestartButton = new(new Vector2(-0.32f, -0.30f), new Vector2(0.32f, -0.16f));
    private static readonly AxisAlignedBox ResultExitButton = new(new Vector2(-0.32f, -0.48f), new Vector2(0.32f, -0.34f));

    private readonly UiRenderer _uiRenderer;
    private Vector2 _mouseUiPosition;
    private bool _hasValidMousePosition;
    private float _pulsePhase;
    private bool _disposed;

    public bool IsDisposed => _disposed;

    public GameUiOverlay()
    {
        _uiRenderer = new UiRenderer();
    }

    /// <summary>
    /// Updates purely cosmetic UI animation phase and cursor hover position (does not mutate gameplay state).
    /// </summary>
    public void UpdateVisuals(float deltaTime, Vector2 mouseScreenPosition, Vector2i clientSize, bool isMinimized)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (float.IsFinite(deltaTime) && deltaTime > 0f)
        {
            _pulsePhase = (_pulsePhase + (PulseSpeedRadians * deltaTime)) % TwoPi;
        }

        if (isMinimized)
        {
            _hasValidMousePosition = false;
            _mouseUiPosition = Vector2.Zero;
            return;
        }

        _hasValidMousePosition = ClassroomLayout.TryScreenToWorld(
            mouseScreenPosition,
            clientSize,
            out _mouseUiPosition);
    }

    /// <summary>
    /// Evaluates keyboard and mouse interaction for non-playing screens (<see cref="GameState.MainMenu"/>,
    /// <see cref="GameState.Paused"/>, <see cref="GameState.Won"/>, <see cref="GameState.Lost"/>).
    /// </summary>
    public UiAction PollOverlayAction(
        GameState currentState,
        KeyboardState keyboard,
        MouseState mouse,
        Vector2i clientSize,
        bool isMinimized)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(keyboard);
        ArgumentNullException.ThrowIfNull(mouse);

        if (isMinimized || currentState == GameState.Playing)
        {
            return UiAction.None;
        }

        bool hasCursor = ClassroomLayout.TryScreenToWorld(mouse.Position, clientSize, out Vector2 cursorUi);
        bool leftClicked = hasCursor && mouse.IsButtonPressed(MouseButton.Left);

        switch (currentState)
        {
            case GameState.MainMenu:
                if (keyboard.IsKeyPressed(Keys.Enter) ||
                    keyboard.IsKeyPressed(Keys.KeyPadEnter) ||
                    keyboard.IsKeyPressed(Keys.Space) ||
                    (leftClicked && MainMenuStartButton.Contains(cursorUi)))
                {
                    return UiAction.StartGame;
                }

                if (keyboard.IsKeyPressed(Keys.Escape) ||
                    keyboard.IsKeyPressed(Keys.Q) ||
                    (leftClicked && MainMenuExitButton.Contains(cursorUi)))
                {
                    return UiAction.ExitGame;
                }
                break;

            case GameState.Paused:
                if (keyboard.IsKeyPressed(Game.PauseResumeKey) ||
                    keyboard.IsKeyPressed(Keys.Enter) ||
                    (leftClicked && PauseResumeButton.Contains(cursorUi)))
                {
                    return UiAction.ResumeGame;
                }

                if (keyboard.IsKeyPressed(Game.RestartRoundKey) ||
                    (leftClicked && PauseRestartButton.Contains(cursorUi)))
                {
                    return UiAction.RestartRound;
                }

                if (keyboard.IsKeyPressed(Keys.Q) ||
                    (leftClicked && PauseExitButton.Contains(cursorUi)))
                {
                    return UiAction.ExitGame;
                }
                break;

            case GameState.Won:
            case GameState.Lost:
                if (keyboard.IsKeyPressed(Game.RestartRoundKey) ||
                    keyboard.IsKeyPressed(Keys.Enter) ||
                    keyboard.IsKeyPressed(Keys.KeyPadEnter) ||
                    (leftClicked && ResultRestartButton.Contains(cursorUi)))
                {
                    return UiAction.RestartRound;
                }

                if (keyboard.IsKeyPressed(Keys.Escape) ||
                    keyboard.IsKeyPressed(Keys.Q) ||
                    (leftClicked && ResultExitButton.Contains(cursorUi)))
                {
                    return UiAction.ExitGame;
                }
                break;
        }

        return UiAction.None;
    }

    /// <summary>
    /// Renders the UI screen or in-game HUD matching <paramref name="currentState"/> without modifying gameplay state.
    /// </summary>
    public void Render(
        ShaderProgram shader,
        GameState currentState,
        GameScene scene,
        Vector2i clientSize,
        bool isMuted = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader);
        ArgumentNullException.ThrowIfNull(scene);

        _uiRenderer.Begin(clientSize);

        switch (currentState)
        {
            case GameState.MainMenu:
                DrawMainMenuScreen();
                DrawOverlayMuteBadge(isMuted);
                break;

            case GameState.Playing:
                DrawHighSuspicionPerimeterFeedback(scene);
                DrawAimReticle(scene);
                DrawInGameHud(scene, isMuted);
                break;

            case GameState.Paused:
                DrawPauseScreen(scene);
                DrawOverlayMuteBadge(isMuted);
                break;

            case GameState.Won:
                DrawResultScreen(scene, isWin: true);
                DrawOverlayMuteBadge(isMuted);
                break;

            case GameState.Lost:
                DrawResultScreen(scene, isWin: false);
                DrawOverlayMuteBadge(isMuted);
                break;
        }

        _uiRenderer.End(shader);
    }

    private void DrawMainMenuScreen()
    {
        _uiRenderer.DrawPanel(
            MainMenuCardBounds,
            bottomColor: new Vector3(0.11f, 0.13f, 0.22f),
            topColor: new Vector3(0.18f, 0.22f, 0.36f),
            borderColor: new Vector3(0.95f, 0.78f, 0.28f),
            borderThickness: 0.011f);

        // Decorative header accent banner inside card
        _uiRenderer.DrawGradientRect(
            MainMenuCardBounds.Min.X + 0.03f, 0.32f,
            MainMenuCardBounds.Max.X - 0.03f, 0.51f,
            bottomColor: new Vector3(0.14f, 0.32f, 0.24f),
            topColor: new Vector3(0.19f, 0.42f, 0.31f));

        _uiRenderer.DrawCenteredText(
            "LATE AGAIN!",
            centerX: 0f,
            topY: 0.48f,
            pixelScale: 0.0105f,
            color: new Vector3(1.00f, 0.90f, 0.34f));

        _uiRenderer.DrawCenteredText(
            "2D CLASSROOM STEALTH GAME",
            centerX: 0f,
            topY: 0.38f,
            pixelScale: 0.0048f,
            color: new Vector3(0.84f, 0.95f, 0.88f));

        _uiRenderer.DrawCenteredText(
            "REACH THE GREEN TARGET CHAIR UNSEEN!",
            centerX: 0f,
            topY: 0.24f,
            pixelScale: 0.0046f,
            color: new Vector3(0.45f, 0.96f, 0.66f));

        _uiRenderer.DrawCenteredText(
            "WASD: MOVE   CTRL: CROUCH   LMB: THROW PAPER",
            centerX: 0f,
            topY: 0.13f,
            pixelScale: 0.0039f,
            color: new Vector3(0.82f, 0.86f, 0.94f));

        _uiRenderer.DrawCenteredText(
            "DISTRACT THE TEACHER - AVOID 100% SUSPICION",
            centerX: 0f,
            topY: 0.06f,
            pixelScale: 0.0039f,
            color: new Vector3(0.74f, 0.79f, 0.90f));

        bool startHovered = IsHovered(MainMenuStartButton);
        _uiRenderer.DrawButton(
            MainMenuStartButton,
            "[ENTER] START GAME",
            startHovered,
            baseColor: new Vector3(0.16f, 0.56f, 0.34f),
            hoverColor: new Vector3(0.22f, 0.72f, 0.44f),
            borderColor: new Vector3(0.46f, 0.94f, 0.64f),
            textColor: new Vector3(0.98f, 1.00f, 0.98f),
            textScale: 0.0056f);

        bool exitHovered = IsHovered(MainMenuExitButton);
        _uiRenderer.DrawButton(
            MainMenuExitButton,
            "[ESC] EXIT GAME",
            exitHovered,
            baseColor: new Vector3(0.42f, 0.18f, 0.22f),
            hoverColor: new Vector3(0.58f, 0.24f, 0.28f),
            borderColor: new Vector3(0.86f, 0.44f, 0.48f),
            textColor: new Vector3(0.98f, 0.94f, 0.94f),
            textScale: 0.0054f);

        _uiRenderer.DrawCenteredText(
            "PRESS ENTER OR CLICK START TO BEGIN",
            centerX: 0f,
            topY: -0.45f,
            pixelScale: 0.0038f,
            color: new Vector3(0.95f, 0.84f, 0.44f));
    }

    private void DrawInGameHud(GameScene scene, bool isMuted)
    {
        // Top HUD bar occupies Y in [0.885, 1.00], above the classroom blackboard/door/window/clock.
        AxisAlignedBox hudBar = new(new Vector2(-1.00f, 0.885f), new Vector2(1.00f, 1.00f));
        _uiRenderer.DrawGradientRect(
            hudBar,
            bottomColor: new Vector3(0.10f, 0.12f, 0.19f),
            topColor: new Vector3(0.16f, 0.19f, 0.29f));
        _uiRenderer.DrawRect(-1.00f, 0.885f, 1.00f, 0.892f, new Vector3(0.38f, 0.44f, 0.60f));

        float suspicion = scene.Suspicion;
        float normalizedSuspicion = Math.Clamp(suspicion / SuspicionController.MaxSuspicion, 0f, 1f);
        bool isHighSuspicion = suspicion >= HighSuspicionThreshold;
        bool isCautionSuspicion = suspicion >= CautionSuspicionThreshold;
        float pulse01 = 0.5f + (0.5f * MathF.Sin(_pulsePhase));

        Vector3 meterColor = isHighSuspicion
            ? Vector3.Lerp(new Vector3(0.88f, 0.14f, 0.16f), new Vector3(1.00f, 0.44f, 0.18f), pulse01)
            : isCautionSuspicion
                ? new Vector3(0.96f, 0.72f, 0.16f)
                : new Vector3(0.22f, 0.82f, 0.46f);

        Vector3 meterBorder = isHighSuspicion
            ? Vector3.Lerp(new Vector3(0.95f, 0.30f, 0.30f), new Vector3(1.00f, 0.90f, 0.45f), pulse01)
            : new Vector3(0.52f, 0.58f, 0.72f);

        const float HudTextScale = 0.0044f;
        const float HudTextTopY = 0.960f;

        // 1. Suspicion label + dynamic meter + percentage + alert indicator (M6-03, M6-06).
        _uiRenderer.DrawText("SUSP", new Vector2(-0.97f, HudTextTopY), HudTextScale, new Vector3(0.88f, 0.91f, 0.98f));

        AxisAlignedBox meterBounds = new(new Vector2(-0.88f, 0.916f), new Vector2(-0.52f, 0.972f));
        _uiRenderer.DrawProgressBar(
            meterBounds,
            normalizedSuspicion,
            trackColor: new Vector3(0.06f, 0.07f, 0.11f),
            fillColor: meterColor,
            borderColor: meterBorder,
            borderThickness: 0.005f);

        string suspicionPercentText = $"{(int)MathF.Round(suspicion)}%";
        _uiRenderer.DrawText(suspicionPercentText, new Vector2(-0.50f, HudTextTopY), HudTextScale, meterColor);

        if (isHighSuspicion)
        {
            Vector3 dangerColor = Vector3.Lerp(new Vector3(1.00f, 0.25f, 0.25f), new Vector3(1.00f, 0.92f, 0.35f), pulse01);
            _uiRenderer.DrawText("!DANGER!", new Vector2(-0.40f, HudTextTopY), HudTextScale, dangerColor);
        }
        else if (scene.IsPlayerVisibleToTeacher)
        {
            _uiRenderer.DrawText("!SEEN!", new Vector2(-0.40f, HudTextTopY), HudTextScale, new Vector3(1.00f, 0.78f, 0.24f));
        }

        // 2. Remaining paper count + visual paper pips (M6-03).
        int remainingPaper = scene.RemainingPaperCount;
        int startingPaper = scene.StartingPaperCount;
        Vector3 paperTextColor = remainingPaper > 0
            ? new Vector3(0.94f, 0.95f, 0.98f)
            : new Vector3(0.75f, 0.42f, 0.42f);

        _uiRenderer.DrawText(
            $"PAPER {remainingPaper}/{startingPaper}",
            new Vector2(-0.22f, HudTextTopY),
            HudTextScale,
            paperTextColor);

        int maxIcons = Math.Min(startingPaper, 5);
        float pipWidth = 0.024f * _uiRenderer.AspectScaleX;
        float pipHeight = 0.026f;
        float pipStep = pipWidth + (0.010f * _uiRenderer.AspectScaleX);
        float pipStartX = -0.05f;
        float pipBottomY = 0.930f;

        for (int i = 0; i < maxIcons; i++)
        {
            bool available = i < remainingPaper;
            float x0 = pipStartX + (i * pipStep);
            AxisAlignedBox pipBox = new(new Vector2(x0, pipBottomY), new Vector2(x0 + pipWidth, pipBottomY + pipHeight));

            if (available)
            {
                _uiRenderer.DrawRect(pipBox, new Vector3(0.96f, 0.95f, 0.90f));
                _uiRenderer.DrawBorder(pipBox, 0.003f, new Vector3(0.68f, 0.66f, 0.60f));
            }
            else
            {
                _uiRenderer.DrawRect(pipBox, new Vector3(0.22f, 0.24f, 0.32f));
                _uiRenderer.DrawBorder(pipBox, 0.003f, new Vector3(0.36f, 0.39f, 0.48f));
            }
        }

        // 3. Elapsed gameplay timer (M6-03).
        string timeText = $"TIME {scene.GameplayTimer.FormatElapsedTime()}";
        _uiRenderer.DrawText(
            timeText,
            new Vector2(0.08f, HudTextTopY),
            HudTextScale,
            new Vector3(0.76f, 0.92f, 1.00f));

        // 4. Live score indicator read from ScoreCalculator + Mute & Pause key hints.
        int liveScore = scene.FinalScore ?? scene.ScoreCalculator.Calculate(
            scene.ElapsedGameplayTimeSeconds,
            scene.MaxSuspicionReached,
            scene.PaperThrowsUsed,
            isWin: true);

        _uiRenderer.DrawText(
            $"SCORE {liveScore}",
            new Vector2(0.30f, HudTextTopY),
            HudTextScale,
            new Vector3(0.98f, 0.88f, 0.44f));

        string muteLabel = isMuted ? "[M] MUTED" : "[M] AUDIO";
        Vector3 muteColor = isMuted
            ? new Vector3(0.96f, 0.52f, 0.46f)
            : new Vector3(0.58f, 0.84f, 0.72f);

        _uiRenderer.DrawText(
            muteLabel,
            new Vector2(0.53f, HudTextTopY),
            0.0039f,
            muteColor);

        _uiRenderer.DrawText(
            "[ESC] PAUSE",
            new Vector2(0.75f, HudTextTopY),
            0.0039f,
            new Vector3(0.68f, 0.74f, 0.86f));
    }

    private void DrawOverlayMuteBadge(bool isMuted)
    {
        AxisAlignedBox badgeBounds = new(new Vector2(0.68f, 0.89f), new Vector2(0.97f, 0.97f));
        Vector3 border = isMuted
            ? new Vector3(0.92f, 0.46f, 0.42f)
            : new Vector3(0.42f, 0.68f, 0.58f);
        Vector3 textColor = isMuted
            ? new Vector3(0.98f, 0.58f, 0.52f)
            : new Vector3(0.72f, 0.92f, 0.82f);

        _uiRenderer.DrawPanel(
            badgeBounds,
            bottomColor: new Vector3(0.10f, 0.12f, 0.19f),
            topColor: new Vector3(0.15f, 0.18f, 0.27f),
            borderColor: border,
            borderThickness: 0.005f,
            drawShadow: false);

        string label = isMuted ? "[M] MUTED" : "[M] AUDIO ON";
        _uiRenderer.DrawCenteredText(label, badgeBounds.Center.X, 0.944f, 0.0038f, textColor);
    }

    /// <summary>
    /// Draws pulsing crimson edge warning bars around the classroom perimeter when suspicion reaches high danger (M6-06).
    /// </summary>
    private void DrawHighSuspicionPerimeterFeedback(GameScene scene)
    {
        float suspicion = scene.Suspicion;
        if (suspicion < HighSuspicionThreshold)
        {
            return;
        }

        float intensity = Math.Clamp(
            (suspicion - HighSuspicionThreshold) / (SuspicionController.MaxSuspicion - HighSuspicionThreshold),
            0.25f,
            1.0f);

        float pulse01 = 0.5f + (0.5f * MathF.Sin(_pulsePhase));
        float thicknessY = (0.010f + (0.012f * intensity)) * (0.75f + (0.45f * pulse01));
        float thicknessX = thicknessY * _uiRenderer.AspectScaleX;

        Vector3 alertColor = Vector3.Lerp(
            new Vector3(0.65f, 0.08f, 0.12f),
            new Vector3(0.98f, 0.18f, 0.18f),
            pulse01);

        // Top (just below HUD bar), bottom, left, and right warning strips
        _uiRenderer.DrawRect(-1.00f, 0.885f - thicknessY, 1.00f, 0.885f, alertColor);
        _uiRenderer.DrawRect(-1.00f, -1.00f, 1.00f, -1.00f + thicknessY, alertColor);
        _uiRenderer.DrawRect(-1.00f, -1.00f + thicknessY, -1.00f + thicknessX, 0.885f - thicknessY, alertColor);
        _uiRenderer.DrawRect(1.00f - thicknessX, -1.00f + thicknessY, 1.00f, 0.885f - thicknessY, alertColor);
    }

    private void DrawPauseScreen(GameScene scene)
    {
        _uiRenderer.DrawPanel(
            PauseCardBounds,
            bottomColor: new Vector3(0.11f, 0.14f, 0.24f),
            topColor: new Vector3(0.18f, 0.22f, 0.36f),
            borderColor: new Vector3(0.56f, 0.78f, 0.98f),
            borderThickness: 0.010f);

        _uiRenderer.DrawCenteredText(
            "GAME PAUSED",
            centerX: 0f,
            topY: 0.39f,
            pixelScale: 0.0095f,
            color: new Vector3(0.96f, 0.98f, 1.00f));

        string statsLine =
            $"TIME {scene.GameplayTimer.FormatElapsedTime()}   " +
            $"PAPER {scene.RemainingPaperCount}/{scene.StartingPaperCount}   " +
            $"SUSP {(int)MathF.Round(scene.Suspicion)}%";

        _uiRenderer.DrawCenteredText(
            statsLine,
            centerX: 0f,
            topY: 0.21f,
            pixelScale: 0.0042f,
            color: new Vector3(0.80f, 0.88f, 0.98f));

        _uiRenderer.DrawCenteredText(
            "GAMEPLAY UPDATES FROZEN",
            centerX: 0f,
            topY: 0.13f,
            pixelScale: 0.0038f,
            color: new Vector3(0.96f, 0.84f, 0.42f));

        _uiRenderer.DrawButton(
            PauseResumeButton,
            "[ESC] RESUME",
            IsHovered(PauseResumeButton),
            baseColor: new Vector3(0.16f, 0.54f, 0.36f),
            hoverColor: new Vector3(0.22f, 0.70f, 0.46f),
            borderColor: new Vector3(0.46f, 0.92f, 0.64f),
            textColor: new Vector3(0.98f, 1.00f, 0.98f));

        _uiRenderer.DrawButton(
            PauseRestartButton,
            "[R] RESTART ROUND",
            IsHovered(PauseRestartButton),
            baseColor: new Vector3(0.22f, 0.36f, 0.60f),
            hoverColor: new Vector3(0.30f, 0.48f, 0.78f),
            borderColor: new Vector3(0.56f, 0.76f, 0.98f),
            textColor: new Vector3(0.96f, 0.98f, 1.00f));

        _uiRenderer.DrawButton(
            PauseExitButton,
            "[Q] EXIT GAME",
            IsHovered(PauseExitButton),
            baseColor: new Vector3(0.42f, 0.18f, 0.22f),
            hoverColor: new Vector3(0.58f, 0.24f, 0.28f),
            borderColor: new Vector3(0.86f, 0.44f, 0.48f),
            textColor: new Vector3(0.98f, 0.94f, 0.94f));
    }

    private void DrawResultScreen(GameScene scene, bool isWin)
    {
        Vector3 cardBottom = isWin ? new Vector3(0.09f, 0.20f, 0.16f) : new Vector3(0.22f, 0.09f, 0.12f);
        Vector3 cardTop = isWin ? new Vector3(0.14f, 0.30f, 0.23f) : new Vector3(0.34f, 0.13f, 0.17f);
        Vector3 cardBorder = isWin ? new Vector3(0.36f, 0.96f, 0.60f) : new Vector3(0.96f, 0.32f, 0.34f);

        _uiRenderer.DrawPanel(
            ResultCardBounds,
            bottomColor: cardBottom,
            topColor: cardTop,
            borderColor: cardBorder,
            borderThickness: 0.011f);

        string headline = isWin ? "SEAT REACHED - YOU WIN!" : "CAUGHT - GAME OVER!";
        Vector3 headlineColor = isWin
            ? new Vector3(0.46f, 1.00f, 0.68f)
            : new Vector3(1.00f, 0.42f, 0.42f);

        _uiRenderer.DrawCenteredText(
            headline,
            centerX: 0f,
            topY: 0.44f,
            pixelScale: 0.0076f,
            color: headlineColor);

        string subtitle = isWin
            ? "YOU SLIPPED INTO CLASS WITHOUT GETTING BUSTED"
            : "THE TEACHER SPOTTED YOU SNEAKING IN LATE";

        _uiRenderer.DrawCenteredText(
            subtitle,
            centerX: 0f,
            topY: 0.32f,
            pixelScale: 0.0038f,
            color: new Vector3(0.88f, 0.92f, 0.95f));

        int finalScore = scene.FinalScore ?? scene.ScoreCalculator.Calculate(
            scene.ElapsedGameplayTimeSeconds,
            scene.MaxSuspicionReached,
            scene.PaperThrowsUsed,
            isWin);

        // Highlighted score box
        AxisAlignedBox scoreBox = new(new Vector2(-0.34f, 0.08f), new Vector2(0.34f, 0.23f));
        _uiRenderer.DrawPanel(
            scoreBox,
            bottomColor: new Vector3(0.08f, 0.10f, 0.15f),
            topColor: new Vector3(0.13f, 0.16f, 0.24f),
            borderColor: new Vector3(0.98f, 0.84f, 0.32f),
            borderThickness: 0.006f,
            drawShadow: false);

        _uiRenderer.DrawCenteredText(
            $"FINAL SCORE: {finalScore}",
            centerX: 0f,
            topY: 0.185f,
            pixelScale: 0.0068f,
            color: new Vector3(1.00f, 0.90f, 0.36f));

        string breakdownLine =
            $"TIME {scene.GameplayTimer.FormatElapsedTime()}   " +
            $"MAX SUSP {(int)MathF.Round(scene.MaxSuspicionReached)}%   " +
            $"THROWS {scene.PaperThrowsUsed}";

        _uiRenderer.DrawCenteredText(
            breakdownLine,
            centerX: 0f,
            topY: 0.01f,
            pixelScale: 0.0041f,
            color: new Vector3(0.84f, 0.90f, 0.96f));

        _uiRenderer.DrawCenteredText(
            "PRESS R OR ENTER TO RESTART",
            centerX: 0f,
            topY: -0.07f,
            pixelScale: 0.0039f,
            color: new Vector3(0.98f, 0.86f, 0.46f));

        string restartLabel = isWin ? "[R / ENTER] PLAY AGAIN" : "[R / ENTER] TRY AGAIN";
        _uiRenderer.DrawButton(
            ResultRestartButton,
            restartLabel,
            IsHovered(ResultRestartButton),
            baseColor: new Vector3(0.16f, 0.56f, 0.36f),
            hoverColor: new Vector3(0.22f, 0.72f, 0.46f),
            borderColor: new Vector3(0.46f, 0.94f, 0.64f),
            textColor: new Vector3(0.98f, 1.00f, 0.98f));

        _uiRenderer.DrawButton(
            ResultExitButton,
            "[ESC] EXIT GAME",
            IsHovered(ResultExitButton),
            baseColor: new Vector3(0.42f, 0.18f, 0.22f),
            hoverColor: new Vector3(0.58f, 0.24f, 0.28f),
            borderColor: new Vector3(0.86f, 0.44f, 0.48f),
            textColor: new Vector3(0.98f, 0.94f, 0.94f));
    }

    /// <summary>
    /// Draws a subtle crosshair reticle at the mouse cursor world position during active gameplay.
    /// </summary>
    private void DrawAimReticle(GameScene scene)
    {
        if (!_hasValidMousePosition ||
            !ClassroomLayout.WorldBounds.Contains(_mouseUiPosition) ||
            _mouseUiPosition.Y >= 0.885f)
        {
            return;
        }

        bool hasPaper = scene.RemainingPaperCount > 0;
        Vector3 reticleColor = hasPaper
            ? new Vector3(0.98f, 0.92f, 0.42f)
            : new Vector3(0.62f, 0.44f, 0.44f);

        float cx = _mouseUiPosition.X;
        float cy = _mouseUiPosition.Y;
        float thickY = 0.004f;
        float thickX = thickY * _uiRenderer.AspectScaleX;
        float innerGapY = 0.010f;
        float innerGapX = innerGapY * _uiRenderer.AspectScaleX;
        float outerLenY = 0.028f;
        float outerLenX = outerLenY * _uiRenderer.AspectScaleX;

        // Four subtle crosshair ticks + tiny center dot.
        _uiRenderer.DrawRect(cx - outerLenX, cy - thickY * 0.5f, cx - innerGapX, cy + thickY * 0.5f, reticleColor);
        _uiRenderer.DrawRect(cx + innerGapX, cy - thickY * 0.5f, cx + outerLenX, cy + thickY * 0.5f, reticleColor);
        _uiRenderer.DrawRect(cx - thickX * 0.5f, cy - outerLenY, cx + thickX * 0.5f, cy - innerGapY, reticleColor);
        _uiRenderer.DrawRect(cx - thickX * 0.5f, cy + innerGapY, cx + thickX * 0.5f, cy + outerLenY, reticleColor);
        _uiRenderer.DrawRect(cx - thickX * 0.5f, cy - thickY * 0.5f, cx + thickX * 0.5f, cy + thickY * 0.5f, reticleColor);
    }

    private bool IsHovered(AxisAlignedBox buttonBounds) =>
        _hasValidMousePosition && buttonBounds.Contains(_mouseUiPosition);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _uiRenderer?.Dispose();
    }
}
