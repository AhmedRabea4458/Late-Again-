using System;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace LateAgain.Scene;

/// <summary>
/// Samples player keyboard and mouse input independently from rendering (M4-01, M4-04).
/// </summary>
public sealed class PlayerInputController
{
    /// <summary>
    /// Keyboard key used to crouch while held (hold Left Control to crouch, release to stand).
    /// </summary>
    public const Keys CrouchKey = Keys.LeftControl;

    /// <summary>
    /// Gets the raw WASD directional input vector with components in <c>[-1, 1]</c>.
    /// </summary>
    public Vector2 MoveInput { get; private set; }

    /// <summary>
    /// Gets whether the crouch key (<see cref="CrouchKey"/>) is currently held.
    /// </summary>
    public bool IsCrouchPressed { get; private set; }

    /// <summary>
    /// Gets the current mouse position in client-space pixels (origin at top-left, +X right, +Y down).
    /// </summary>
    public Vector2 MouseScreenPosition { get; private set; }

    /// <summary>
    /// Gets the current mouse position converted to classroom world coordinates (<c>[-1, 1] x [-1, 1]</c>).
    /// </summary>
    public Vector2 MouseWorldPosition { get; private set; }

    /// <summary>
    /// Gets whether <see cref="MouseWorldPosition"/> was produced from valid positive viewport dimensions and finite mouse coordinates.
    /// </summary>
    public bool HasValidMouseWorldPosition { get; private set; }

    /// <summary>
    /// Gets whether the left mouse button is currently held down.
    /// </summary>
    public bool IsLeftClickHeld { get; private set; }

    /// <summary>
    /// Gets whether the left mouse button transitioned to pressed on this update.
    /// </summary>
    public bool IsLeftClickPressed { get; private set; }

    /// <summary>
    /// Reads current input state from OpenTK's keyboard and mouse snapshots.
    /// </summary>
    public void Update(KeyboardState keyboard, MouseState mouse, Vector2i viewportSize)
    {
        ArgumentNullException.ThrowIfNull(keyboard);
        ArgumentNullException.ThrowIfNull(mouse);

        float moveX = 0f;
        if (keyboard.IsKeyDown(Keys.A)) moveX -= 1f;
        if (keyboard.IsKeyDown(Keys.D)) moveX += 1f;

        float moveY = 0f;
        if (keyboard.IsKeyDown(Keys.S)) moveY -= 1f;
        if (keyboard.IsKeyDown(Keys.W)) moveY += 1f;

        bool crouchPressed = keyboard.IsKeyDown(CrouchKey);
        bool leftClickHeld = mouse.IsButtonDown(MouseButton.Left);
        bool leftClickPressed = mouse.IsButtonPressed(MouseButton.Left);

        SetState(
            new Vector2(moveX, moveY),
            crouchPressed,
            mouse.Position,
            viewportSize,
            leftClickHeld,
            leftClickPressed);
    }

    /// <summary>
    /// Updates input state directly from sampled values (useful for deterministic testing).
    /// </summary>
    public void SetState(
        Vector2 moveInput,
        bool isCrouchPressed,
        Vector2 mouseScreenPosition,
        Vector2i viewportSize,
        bool isLeftClickHeld,
        bool isLeftClickPressed)
    {
        MoveInput = moveInput;
        IsCrouchPressed = isCrouchPressed;
        MouseScreenPosition = mouseScreenPosition;
        HasValidMouseWorldPosition = ClassroomLayout.TryScreenToWorld(
            mouseScreenPosition,
            viewportSize,
            out Vector2 mouseWorldPosition);
        MouseWorldPosition = mouseWorldPosition;
        IsLeftClickHeld = isLeftClickHeld;
        IsLeftClickPressed = isLeftClickPressed;
    }

    /// <summary>
    /// Clears all sampled input values (for example, when resetting input state).
    /// </summary>
    public void Clear()
    {
        MoveInput = Vector2.Zero;
        IsCrouchPressed = false;
        IsLeftClickHeld = false;
        IsLeftClickPressed = false;
    }
}
