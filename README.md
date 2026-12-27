# Late Again! — 2D Classroom Stealth Game

**Course:** IT381 – Computer Graphics  
**Tech Stack:** C# (.NET 9) · OpenTK 4.8.2 · OpenGL 3.3 Core Profile

**Late Again!** is a 2D classroom stealth game built from scratch on an OpenGL 3.3 Core Profile vertex-color rendering pipeline. You play a student sneaking in late through the back-left classroom door who must navigate around desks and chairs, time the teacher's lecture/scanning cycle, crouch to reduce detection, throw crumpled paper balls to create distractions, and reach the highlighted empty target chair at the back-right before the Suspicion Meter hits **100%**.

---

## 1. Prerequisites

- **.NET 9.0 SDK** (`9.0.x` or newer — verify with `dotnet --version`)
- **Desktop GPU & Driver** supporting **OpenGL 3.3 Core Profile** (Windows 10/11, Linux x64, or macOS)
- **OpenTK 4.8.2** (automatically restored via NuGet from `LateAgain.csproj`)

---

## 2. Build & Run

From the repository root:

```powershell
# Clean non-incremental build (verifies 0 warnings and 0 errors)
dotnet build --no-incremental

# Launch the game
dotnet run
```

On startup, the console prints the negotiated OpenGL version, major/minor numbers, GPU vendor, and renderer string, and opens a `1000x600` window at the **Main Menu** overlay.

---

## 3. Controls

| Input | Context | Action |
|---|---|---|
| `Enter` / `Space` / **Left Click** `[START GAME]` | Main Menu | Start a new round (`MainMenu -> Playing`) |
| `W` `A` `S` `D` | Playing | Move student (Up, Left, Down, Right; normalized diagonals) |
| `Left Ctrl` *(hold)* | Playing | Crouch (`0.6x` movement speed; suspicion rises at `4%/s` instead of `10%/s`) |
| **Mouse Cursor** + **Left Click** | Playing | Aim and throw a paper ball toward cursor (`5` throws per round) |
| `Esc` | Playing | Pause round (`Playing -> Paused`) |
| `Esc` / `Enter` / **Left Click** `[RESUME]` | Paused | Resume round (`Paused -> Playing`) |
| `R` / **Left Click** `[RESTART]` | Paused / Won / Lost | Restart round with fresh timer, suspicion, and paper supply |
| `Enter` | Won / Lost | Play Again / Try Again (`RestartGame()`) |
| `Q` (or `Esc` in Main Menu / Won / Lost) | Menus / Overlays | Exit application cleanly |
| Window Close (`X` / `Alt+F4`) | Any | Release OpenGL resources and close window |

---

## 4. Architecture Overview

Simulation and rendering are strictly separated: gameplay controllers mutate state exclusively inside `IUpdatable.Update(float deltaTime)` during `GameState.Playing`, whereas renderers upload `Matrix3` model transforms (`uModel`) and issue draw calls without mutating gameplay state.

```text
LateAgain/
├── Program.cs                        # GameWindow lifecycle, clamped DeltaTime (<= 0.1s), viewport & GL cleanup
├── GameState.cs / GameStateManager.cs# Authoritative state machine (MainMenu, Playing, Paused, Won, Lost)
├── Shaders/
│   ├── vertex.glsl                   # #version 330 core: aPosition (loc 0), aColor (loc 1), uniform mat3 uModel
│   └── fragment.glsl                 # Interpolated per-vertex RGB output
├── Graphics/
│   ├── ShaderProgram.cs              # GLSL compilation, linking, cached uniform location uploads, Dispose
│   ├── Geometry.cs                   # VAO/VBO wrapper, PositionColorLayout (X,Y,R,G,B), GL error checks
│   ├── Primitives2D.cs               # Reusable line, circle (filled/outlined), and midpoint ellipse generators
│   └── Transform2D.cs                # Row-vector 2D affine matrices (Translation, Rotation, Scale, Shear, Around)
├── Scene/
│   ├── ClassroomLayout.cs            # Normalized [-1, 1]^2 world coordinates, furniture layout, ScreenToWorld
│   ├── GameScene.cs                  # Scene object registry, IUpdatable dispatch, back-to-front render order
│   ├── CollisionService.cs           # Playable-area boundary clamping & axis-separated obstacle sliding
│   ├── PlayerInputController.cs      # Keyboard/mouse sampling & safe mouse-to-world conversion
│   ├── PlayerController.cs           # DeltaTime WASD movement, facing sign, and crouch modifier
│   ├── PaperProjectile.cs            # Reusable projectile state, bounds, Activate / Deactivate / Reset
│   ├── PaperThrowController.cs       # Aim normalization, single-click launch latch, sub-stepped impact, supply
│   ├── DistractionEvent.cs           # Immutable impact payload (ImpactPosition, DurationSeconds, TargetId)
│   ├── TeacherController.cs          # Timed Teaching (3.0s) / Scanning (4.0s) cycle & distraction investigation (2.5s)
│   ├── PlayerVisibilityDetector.cs   # Range (1.1 units) & forward-hemisphere dot-product visibility check
│   ├── SuspicionController.cs        # Suspicion accumulation, crouch reduction, recovery (25%/s), 100% Lose trigger
│   ├── WinConditionController.cs     # Single-shot AABB overlap detection with the empty TargetChair
│   ├── GameplayTimer.cs              # Active-play elapsed timer & mm:ss formatting
│   ├── ScoreCalculator.cs            # Deterministic end-of-round score calculation & clamping (>= 0)
│   └── *Renderer.cs                  # Reusable GPU renderers (background, desks, chairs, characters, 3 animations)
└── UI/
    ├── PixelFont5x7.cs               # Built-in 5x7 bitmap glyph table for crisp zero-texture text
    ├── UiRenderer.cs                 # Single-VAO DynamicDraw 2D batch renderer for panels, bars, buttons, text
    └── GameUiOverlay.cs              # Main Menu, top HUD, high-suspicion edge alert, Pause, and Win/Lose screens
```

### Key Subsystems
- **`GameStateManager`:** Enforces valid transitions between `MainMenu`, `Playing`, `Paused`, `Won`, and `Lost`, broadcasting `StateChanged` and `RoundRestarted` so round systems reset atomically.
- **`CollisionService`:** Clamps the player's full AABB (`0.072 x 0.100`) inside `PlayableBounds` across all four walls and resolves movement against 12 solid furniture obstacles (7 desks + 5 non-target chairs) with sub-stepping while leaving `TargetChair` (`Chair_R2C3_Target`) reachable.
- **`PaperThrowController` & `TeacherController`:** Left Click launches a sub-stepped `PaperProjectile` from a 5-ball round supply. First contact with furniture, the blackboard, window, door, or perimeter walls deactivates the projectile and dispatches one `DistractionEvent`, interrupting the teacher into `InvestigatingDistraction` for `2.5s` before restoring the interrupted `Teaching`/`Scanning` timer.
- **`WinConditionController` & `ScoreCalculator`:** Reaching `TargetChair` triggers `Won` once; `100%` suspicion triggers `Lost` once. `ScoreCalculator` finalizes `Base(1000) + WinBonus(500) - 10*Time - 5*MaxSuspicion - 50*Throws` (clamped `>= 0`).
- **OpenGL 3.3 Pipeline, HUD & Idempotent Cleanup:** All world geometry and the single-draw-call 2D `GameUiOverlay` share `ShaderProgram` and `PositionColorLayout`. `Game.ReleaseGraphicsResources` unbinds `VAO`/`VBO`/`Program` while the context is current and disposes every renderer and shader exactly once across `OnUnload` and `Dispose(bool)`.

---

## 5. Known Limitations

1. **Immediate Teacher Facing & Position Snap:** When the teacher switches between `Scanning` sectors or finishes `InvestigatingDistraction` and restores the interrupted `Teaching`/`Scanning` state, `FacingDirection`/`VisionDirection` and `Position` snap immediately to the target state rather than interpolating smoothly over time. Additionally, `TeacherRenderer` flips horizontally based on `FacingDirection.X < 0`, so the center scan vector `(0, -1)` keeps the right-facing sprite silhouette while `VisionDirection` points straight down (`-Y`).
2. **Geometric Half-Plane Vision (No Desk Raycast Occlusion or Drawn Cone):** `PlayerVisibilityDetector` checks radial distance (`<= 1.1` world units) and forward half-plane angle (`dot > 0`) without desk line-of-sight occlusion; visual vision-cone rendering (`B-05`) was deferred with the optional M7 bonus backlog.
3. **Full-Viewport Aspect Scaling on Non-5:3 Window Resizes:** Resizing away from the default `1000x600` (`5:3`) ratio stretches the classroom world proportionally across `GL.Viewport` rather than letterboxing, though `ClassroomLayout.TryScreenToWorld` and `UiRenderer` scale with live `ClientSize` so mouse aiming and UI text remain aligned.
4. **Opaque Vertex-Color UI Cards:** `Shaders/fragment.glsl` outputs opaque RGB (`alpha = 1.0`), so menu/pause/result overlays render as solid framed cards over the classroom backdrop rather than translucent alpha-blended panels.
