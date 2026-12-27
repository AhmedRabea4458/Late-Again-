using System;
using System.Collections.Generic;

using OpenTK.Mathematics;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using OpenTK.Graphics.OpenGL4;
using LateAgain.Audio;
using LateAgain.Graphics;
using LateAgain.Scene;
using LateAgain.UI;

namespace LateAgain;

public class Game : GameWindow
{
    // M2-03 / M2-04: clamp extreme frame-time spikes (e.g. window drag or debugger pause) in seconds.
    public const float MaxDeltaTimeSeconds = 0.1f;

    /// <summary>
    /// Keyboard key used to toggle pause and resume during active gameplay (M5-11).
    /// </summary>
    public const Keys PauseResumeKey = Keys.Escape;

    /// <summary>
    /// Keyboard key used to restart the current round while paused or after round completion.
    /// </summary>
    public const Keys RestartRoundKey = Keys.R;

    /// <summary>
    /// Keyboard key used to toggle audio mute/unmute without altering gameplay state.
    /// </summary>
    public const Keys MuteToggleKey = Keys.M;

    private readonly List<IUpdatable> updatables = new();

    private ShaderProgram? shader;
    private GameScene? scene;
    private GameUiOverlay? uiOverlay;
    private AudioManager? audioManager;
    private string _lastHudTitle = string.Empty;
    private bool _graphicsResourcesReleased;

    /// <summary>
    /// Gets whether audio output is currently muted.
    /// </summary>
    public bool IsAudioMuted => audioManager?.IsMuted ?? false;

    /// <summary>
    /// Gets whether OpenGL scene and shader resources owned by this window have been released (M6-08).
    /// </summary>
    public bool AreGraphicsResourcesReleased => _graphicsResourcesReleased;

    /// <summary>
    /// Gets the centralized state manager controlling the game lifecycle and valid transitions.
    /// </summary>
    public GameStateManager StateManager { get; } = new();

    /// <summary>
    /// Gets the current high-level game state.
    /// </summary>
    public GameState CurrentState => StateManager.CurrentState;

    /// <summary>
    /// Gets or sets whether gameplay is paused via <see cref="StateManager"/>.
    /// When <see langword="true"/>, time-dependent scene updates stop while rendering continues without mutating state.
    /// </summary>
    public bool IsPaused
    {
        get => StateManager.CurrentState == GameState.Paused;
        set
        {
            if (value)
            {
                StateManager.PauseGame();
            }
            else
            {
                StateManager.ResumeGame();
            }
        }
    }

    /// <summary>
    /// Gets whether time-dependent scene updates are permitted to run on the current frame.
    /// </summary>
    public bool CanUpdate => StateManager.IsPlaying;

    /// <summary>
    /// Toggles between <see cref="GameState.Playing"/> and <see cref="GameState.Paused"/> without affecting Won/Lost/MainMenu states (M5-11).
    /// </summary>
    public bool TogglePause()
    {
        if (CurrentState == GameState.Playing)
        {
            bool paused = StateManager.PauseGame();
            if (paused)
            {
                scene?.PlayerInput.Clear();
            }
            return paused;
        }

        if (CurrentState == GameState.Paused)
        {
            return StateManager.ResumeGame();
        }

        return false;
    }

    /// <summary>
    /// Restarts the round and resets gameplay inventory, timer, suspicion, and score.
    /// </summary>
    public bool RestartRound()
    {
        scene?.PlayerInput.Clear();
        return StateManager.RestartGame();
    }

    /// <summary>
    /// Gets the most recent clamped frame delta time in seconds measured by <see cref="OnUpdateFrame"/>.
    /// </summary>
    public float LastDeltaTime { get; private set; }

    public Game(
        GameWindowSettings gameSettings,
        NativeWindowSettings nativeSettings)
        : base(gameSettings, nativeSettings)
    {
    }

    /// <summary>
    /// Registers a scene object to receive per-frame <see cref="IUpdatable.Update"/> calls while <see cref="CanUpdate"/> is true.
    /// </summary>
    /// <param name="updatable">The updatable object to register.</param>
    public void RegisterUpdatable(IUpdatable updatable)
    {
        ArgumentNullException.ThrowIfNull(updatable);

        if (!updatables.Contains(updatable))
        {
            updatables.Add(updatable);
        }
    }

    /// <summary>
    /// Removes a previously registered scene object from the update loop.
    /// </summary>
    /// <param name="updatable">The updatable object to remove.</param>
    /// <returns><see langword="true"/> if the object was found and removed; otherwise, <see langword="false"/>.</returns>
    public bool UnregisterUpdatable(IUpdatable updatable)
    {
        ArgumentNullException.ThrowIfNull(updatable);
        return updatables.Remove(updatable);
    }

    /// <summary>
    /// Converts OpenTK's elapsed frame time in seconds to single-precision seconds and clamps extreme spikes.
    /// </summary>
    /// <param name="elapsedSeconds">Elapsed time in seconds from <see cref="FrameEventArgs.Time"/>.</param>
    /// <returns>A safe delta time in seconds within <c>[0, MaxDeltaTimeSeconds]</c>.</returns>
    private static float ComputeDeltaTimeSeconds(double elapsedSeconds)
    {
        if (!double.IsFinite(elapsedSeconds) || elapsedSeconds <= 0.0)
        {
            return 0f;
        }

        return MathF.Min((float)elapsedSeconds, MaxDeltaTimeSeconds);
    }

    private void UpdateScene(float deltaTime)
    {
        if (!CanUpdate || deltaTime <= 0f)
        {
            return;
        }

        for (int i = 0; i < updatables.Count; i++)
        {
            updatables[i].Update(deltaTime);
        }
    }

    protected override void OnLoad()
    {
        base.OnLoad();

        // Drain any pre-existing benign GL error flag before initializing owned resources.
        while (GL.GetError() != OpenTK.Graphics.OpenGL4.ErrorCode.NoError)
        {
        }

        // Set the initial viewport using framebuffer dimensions (guarded against zero-sized surfaces).
        UpdateViewport(FramebufferSize.X, FramebufferSize.Y);

        // Set the fallback clear color.
        GL.ClearColor(0.12f, 0.08f, 0.18f, 1.0f);

        // Get OpenGL information.
        string version = GL.GetString(StringName.Version);
        string vendor = GL.GetString(StringName.Vendor);
        string renderer = GL.GetString(StringName.Renderer);

        GL.GetInteger(GetPName.MajorVersion, out int major);
        GL.GetInteger(GetPName.MinorVersion, out int minor);

        Console.WriteLine("===== OpenGL Information =====");
        Console.WriteLine($"OpenGL Version: {version}");
        Console.WriteLine($"OpenGL Major: {major}");
        Console.WriteLine($"OpenGL Minor: {minor}");
        Console.WriteLine($"GPU Vendor: {vendor}");
        Console.WriteLine($"GPU Renderer: {renderer}");
        Console.WriteLine("==============================");

        try
        {
            shader = new ShaderProgram(
                "Shaders/vertex.glsl",
                "Shaders/fragment.glsl"
            );

            // Resolve (and cache) uModel now so a missing uniform fails fast at load time.
            shader.Use();
            shader.SetMatrix3(GameScene.ModelUniformName, Matrix3.Identity);

            scene = new GameScene(gameStateManager: StateManager);
            RegisterUpdatable(scene);

            uiOverlay = new GameUiOverlay();

            audioManager = new AudioManager();
            audioManager.Attach(StateManager, scene);

            UpdateWindowHudTitle();

            Console.WriteLine("Shader compiled and linked, classroom GameScene, UI overlay, and AudioManager initialized.");
        }
        catch
        {
            ReleaseGraphicsResources(hasValidGlContext: true);
            throw;
        }
    }

    protected override void OnUpdateFrame(FrameEventArgs args)
    {
        base.OnUpdateFrame(args);

        if (_graphicsResourcesReleased)
        {
            return;
        }

        // OpenTK's FrameEventArgs.Time reports elapsed time since the last update in seconds.
        float deltaTime = ComputeDeltaTimeSeconds(args.Time);
        LastDeltaTime = deltaTime;

        if (KeyboardState.IsKeyPressed(MuteToggleKey))
        {
            audioManager?.ToggleMute();
        }

        bool isMinimized = WindowState == WindowState.Minimized;
        bool hasValidClientArea = !isMinimized && ClientSize.X > 0 && ClientSize.Y > 0;

        uiOverlay?.UpdateVisuals(deltaTime, MouseState.Position, ClientSize, isMinimized);

        bool stateTransitionedThisFrame = false;

        if (CurrentState == GameState.Playing)
        {
            if (KeyboardState.IsKeyPressed(PauseResumeKey))
            {
                stateTransitionedThisFrame = TogglePause();
                if (stateTransitionedThisFrame)
                {
                    audioManager?.PlayPauseToggle();
                }
            }
        }
        else if (uiOverlay is not null)
        {
            UiAction action = uiOverlay.PollOverlayAction(
                CurrentState,
                KeyboardState,
                MouseState,
                ClientSize,
                isMinimized);

            switch (action)
            {
                case UiAction.StartGame:
                    stateTransitionedThisFrame = StateManager.StartGame();
                    if (stateTransitionedThisFrame)
                    {
                        scene?.PlayerInput.Clear();
                        scene?.PaperThrowController.ClearInputLatch();
                        audioManager?.PlayUiClick();
                    }
                    break;

                case UiAction.ResumeGame:
                    stateTransitionedThisFrame = StateManager.ResumeGame();
                    if (stateTransitionedThisFrame)
                    {
                        scene?.PlayerInput.Clear();
                        scene?.PaperThrowController.ClearInputLatch();
                        audioManager?.PlayPauseToggle();
                    }
                    break;

                case UiAction.RestartRound:
                    stateTransitionedThisFrame = RestartRound();
                    if (stateTransitionedThisFrame)
                    {
                        audioManager?.PlayUiClick();
                    }
                    break;

                case UiAction.ExitGame:
                    Close();
                    return;
            }
        }

        if (scene is not null)
        {
            // Skip gameplay input sampling on the exact frame a menu/overlay button click transitioned into Playing
            // so a Left-Click on START/RESUME/RESTART never accidentally throws a paper ball.
            if (CanUpdate && hasValidClientArea && !stateTransitionedThisFrame)
            {
                scene.PlayerInput.Update(KeyboardState, MouseState, ClientSize);
            }
            else
            {
                scene.PlayerInput.Clear();
            }
        }

        if (!stateTransitionedThisFrame)
        {
            UpdateScene(deltaTime);
        }

        audioManager?.Update(deltaTime, CurrentState, scene?.Suspicion ?? 0f);
        UpdateWindowHudTitle();
    }

    private void UpdateWindowHudTitle()
    {
        if (scene is null)
        {
            return;
        }

        string muteSuffix = IsAudioMuted ? " | Muted" : string.Empty;
        string formattedTime = scene.GameplayTimer.FormatElapsedTime();
        string nextTitle = CurrentState switch
        {
            GameState.MainMenu =>
                $"Late Again! | MAIN MENU{muteSuffix} | Enter / Click: Start Game | M: Mute | Esc: Exit",
            GameState.Paused =>
                $"Late Again! | PAUSED{muteSuffix} | Paper: {scene.RemainingPaperCount}/{scene.StartingPaperCount} | " +
                $"Time: {formattedTime} | Suspicion: {scene.Suspicion:0}% | Esc: Resume | R: Restart | M: Mute",
            GameState.Won or GameState.Lost =>
                $"Late Again! | {(CurrentState == GameState.Won ? "WON" : "LOST")}{muteSuffix} | Score: {scene.FinalScore ?? 0} | " +
                $"Time: {formattedTime} | Max Suspicion: {scene.MaxSuspicionReached:0}% | Throws: {scene.PaperThrowsUsed} | R: Restart",
            _ =>
                $"Late Again! | Paper: {scene.RemainingPaperCount}/{scene.StartingPaperCount} | " +
                $"Time: {formattedTime} | Suspicion: {scene.Suspicion:0}%{muteSuffix} | M: Mute | Esc: Pause"
        };

        if (!string.Equals(nextTitle, _lastHudTitle, StringComparison.Ordinal))
        {
            _lastHudTitle = nextTitle;
            Title = nextTitle;
        }
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);

        // Skip rendering when resources have been released or when the window is minimized to a 0x0 surface (M6-07, M6-08).
        if (_graphicsResourcesReleased ||
            WindowState == WindowState.Minimized ||
            FramebufferSize.X <= 0 ||
            FramebufferSize.Y <= 0 ||
            ClientSize.X <= 0 ||
            ClientSize.Y <= 0)
        {
            return;
        }

        GL.Clear(ClearBufferMask.ColorBufferBit);

        if (shader is not null && scene is not null)
        {
            shader.Use();
            scene.Render(shader);
            uiOverlay?.Render(shader, CurrentState, scene, ClientSize, IsAudioMuted);
        }

        SwapBuffers();
    }

    protected override void OnResize(ResizeEventArgs e)
    {
        base.OnResize(e);

        // Keep OpenGL viewport synchronized with framebuffer pixel dimensions across window and DPI resizes (M6-07).
        UpdateViewport(FramebufferSize.X, FramebufferSize.Y);
    }

    protected override void OnFramebufferResize(FramebufferResizeEventArgs e)
    {
        base.OnFramebufferResize(e);

        // Update the viewport when framebuffer size changes, ignoring zero-sized minimized dimensions (M6-07).
        UpdateViewport(e.Width, e.Height);
    }

    private static void UpdateViewport(int framebufferWidth, int framebufferHeight)
    {
        if (framebufferWidth <= 0 || framebufferHeight <= 0)
        {
            return;
        }

        GL.Viewport(0, 0, framebufferWidth, framebufferHeight);
    }

    protected override void OnUnload()
    {
        // Release all owned OpenGL VAOs, VBOs, and shaders once while the GL context is still current (M6-08).
        ReleaseGraphicsResources(hasValidGlContext: true);

        base.OnUnload();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_graphicsResourcesReleased)
        {
            bool contextAvailable = Context is not null;
            ReleaseGraphicsResources(hasValidGlContext: contextAvailable);
        }

        base.Dispose(disposing);
    }

    private void ReleaseGraphicsResources(bool hasValidGlContext)
    {
        if (_graphicsResourcesReleased)
        {
            return;
        }

        _graphicsResourcesReleased = true;
        updatables.Clear();

        AudioManager? audioToDispose = audioManager;
        audioManager = null;
        audioToDispose?.Dispose();

        GameUiOverlay? uiToDispose = uiOverlay;
        uiOverlay = null;

        GameScene? sceneToDispose = scene;
        scene = null;

        ShaderProgram? shaderToDispose = shader;
        shader = null;

        if (!hasValidGlContext)
        {
            return;
        }

        try
        {
            if (Context is not null && !Context.IsCurrent)
            {
                MakeCurrent();
            }

            // Unbind active VAO, VBO, and shader program so OpenGL frees deleted objects immediately.
            GL.BindVertexArray(0);
            GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
            GL.UseProgram(0);
        }
        catch (Exception)
        {
            // If the native context is already torn down during abnormal exit, avoid masking shutdown.
            return;
        }

        try
        {
            uiToDispose?.Dispose();
        }
        finally
        {
            try
            {
                sceneToDispose?.Dispose();
            }
            finally
            {
                shaderToDispose?.Dispose();
            }
        }
    }
}

public static class Program
{
    public static void Main()
    {
        var gameSettings = GameWindowSettings.Default;

        var nativeSettings = new NativeWindowSettings()
        {
            ClientSize = new Vector2i(ClassroomLayout.DefaultWindowWidth, ClassroomLayout.DefaultWindowHeight),
            Title = "Late Again! - 2D Classroom Game",
            API = ContextAPI.OpenGL,
            APIVersion = new Version(3, 3),
            Profile = ContextProfile.Core
        };

        using var game = new Game(gameSettings, nativeSettings);

        game.Run();
    }
}
