# Late Again! — 2D Classroom Stealth Game

**Course:** IT381 – Computer Graphics  
**Version:** `release/v1.0`  
**Tech Stack:** C# (.NET 9.0) · OpenTK 4.8.2 · OpenGL 3.3 Core Profile · OpenAL / WinMM Audio

**Late Again!** is a 2D classroom stealth game built from scratch on an OpenGL 3.3 Core Profile vertex-color rendering pipeline. You play a student sneaking in late through the back-left classroom door who must navigate around desks and chairs, time the teacher's lecture/scanning cycle, crouch to reduce detection, throw crumpled paper balls to create distractions, and reach the highlighted empty target chair at the back-right before the Suspicion Meter hits **100%**.

---

## 1. Prerequisites

- **.NET 9.0 SDK** (`9.0.x` or newer — verify with `dotnet --version`)
- **Desktop GPU & Driver** supporting **OpenGL 3.3 Core Profile** (Windows 10/11, Linux x64, or macOS)
- **OpenTK 4.8.2** (automatically restored via NuGet from `LateAgain.csproj`; zero additional NuGet packages required)
- **Audio:** Optional native OpenAL runtime (`openal32.dll` / `soft_oal.dll`). On Windows without OpenAL installed, `AudioManager` automatically falls back to built-in `winmm.dll` (`waveOut`), or runs silently if no audio hardware is available.

---

## 2. Build & Run

From the repository root:

```powershell
# Clean non-incremental build (verifies 0 warnings and 0 errors)
dotnet build --no-incremental

# Launch the game
dotnet run
```

On startup, the console prints the negotiated OpenGL version, major/minor numbers, GPU vendor/renderer, and active audio backend (`OpenAL`, `WinMM`, or `Silent`), then opens a `1000x600` window at the **Main Menu** overlay.

---

## 3. Controls

| Input | Context | Action |
|---|---|---|
| `Enter` / `Space` / **Left Click** `[START GAME]` | Main Menu | Start a new round (`MainMenu -> Playing`) |
| `W` `A` `S` `D` | Playing | Move student (Up, Left, Down, Right; normalized diagonals) |
| `Left Ctrl` *(hold)* | Playing | Crouch (`0.6x` movement speed; suspicion rises at `12%/s` instead of `30%/s`) |
| **Mouse Cursor** + **Left Click** | Playing | Aim crosshair reticle and throw a paper ball (`5` throws per round) |
| `M` | Any | Toggle audio mute / unmute (`[M] AUDIO` / `[M] MUTED` HUD badge) |
| `Esc` | Playing | Pause round (`Playing -> Paused`; pauses BGM preserving offset) |
| `Esc` / `Enter` / **Left Click** `[RESUME]` | Paused | Resume round (`Paused -> Playing`; resumes BGM) |
| `R` / **Left Click** `[RESTART]` | Paused / Won / Lost | Restart round with fresh timer, suspicion, paper supply, and BGM |
| `Enter` | Won / Lost | Play Again / Try Again (`RestartGame()`) |
| `Q` (or `Esc` in Main Menu / Won / Lost) | Menus / Overlays | Exit application cleanly |
| Window Close (`X` / `Alt+F4`) | Any | Release OpenGL & audio resources and close window |

---

## 4. Architecture Overview

Simulation and rendering are strictly separated: gameplay controllers mutate state exclusively inside `IUpdatable.Update(float deltaTime)` during `GameState.Playing`, whereas renderers upload `Matrix3` model transforms (`uModel`) and issue draw calls without mutating gameplay state.

```text
LateAgain/
├── Program.cs                        # GameWindow lifecycle, clamped DeltaTime (<= 0.1s), viewport, M mute, cleanup
├── GameState.cs / GameStateManager.cs# Authoritative state machine (MainMenu, Playing, Paused, Won, Lost)
├── assets/audio/                     # Bundled PCM WAV audio assets (copied to output via LateAgain.csproj)
├── Audio/
│   └── AudioManager.cs               # OpenAL primary + Windows WinMM fallback + silent fallback, WAV decoder
├── Shaders/
│   ├── vertex.glsl                   # #version 330 core: aPosition (loc 0), aColor (loc 1), uniform mat3 uModel
│   └── fragment.glsl                 # Opaque interpolated per-vertex RGB output (alpha = 1.0)
├── Graphics/
│   ├── ShaderProgram.cs              # GLSL compilation, linking, cached uniform location uploads, Dispose
│   ├── Geometry.cs                   # VAO/VBO wrapper, PositionColorLayout (X,Y,R,G,B), GL error checks
│   ├── Primitives2D.cs               # Reusable line, circle (filled/outlined), and midpoint ellipse generators
│   └── Transform2D.cs                # Row-vector 2D affine matrices (Translation, Rotation, Scale, Shear, Around)
├── Scene/
│   ├── ClassroomLayout.cs            # Normalized [-1, 1]^2 world coordinates, furniture layout, TryScreenToWorld
│   ├── GameScene.cs                  # Scene object registry, IUpdatable dispatch, 8-layer back-to-front render
│   ├── CollisionService.cs           # Playable-area boundary clamping & axis-separated obstacle sliding
│   ├── PlayerInputController.cs      # Keyboard/mouse sampling & safe mouse-to-world conversion
│   ├── PlayerController.cs           # DeltaTime WASD movement, facing sign, and crouch modifier
│   ├── PaperProjectile.cs            # Reusable projectile state, bounds, Activate / Deactivate / Reset
│   ├── PaperThrowController.cs       # Aim normalization, single-click launch latch, sub-stepped impact, supply
│   ├── DistractionEvent.cs           # Immutable impact payload (ImpactPosition, DurationSeconds, TargetId)
│   ├── TeacherController.cs          # Teaching (3.0s) / Scanning (4.0s), smooth turning, investigation (2.5s)
│   ├── PlayerVisibilityDetector.cs   # Range (1.1 units) & forward-hemisphere dot-product visibility check
│   ├── SuspicionController.cs        # 30%/s stand, 12%/s crouch, 0.75s grace, 6%/s decay, 100% Lose trigger
│   ├── WinConditionController.cs     # Single-shot AABB overlap detection with the empty TargetChair
│   ├── GameplayTimer.cs              # Active-play elapsed timer & mm:ss formatting
│   ├── ScoreCalculator.cs            # Deterministic end-of-round score calculation & clamping (>= 0)
│   └── *Renderer.cs                  # Reusable GPU renderers (background, desks, chairs, characters, 3 animations)
└── UI/
    ├── PixelFont5x7.cs               # Built-in 5x7 bitmap glyph table for crisp zero-texture text
    ├── UiRenderer.cs                 # Single-VAO DynamicDraw 2D batch renderer for panels, bars, buttons, text
    └── GameUiOverlay.cs              # Main Menu, top HUD, aim reticle, mute badge, Pause, and Win/Lose screens
```

---

## 5. Implemented Features & Bonuses

- **Audio & Multimedia Bonus (`Audio/AudioManager.cs`):**
  - OpenTK `OpenTK.Audio.OpenAL` primary backend, automatic Windows `winmm.dll` (`waveOut`) multi-voice fallback, and silent no-op fallback if hardware or files are missing.
  - Bundled WAV assets copied via `Assets\**\*` (`CopyToOutputDirectory=PreserveNewest`) and resolved relative to `AppContext.BaseDirectory` (case-insensitive matching for `assets/audio/`).
  - Automatic PCM16 WAV decoding (supports 8/16/24/32-bit PCM & 32-bit float; downsamples `> 48 kHz` rates like `sfx_win.wav` to `48 kHz`).
  - `bgm_loop.wav` loops during `Playing`, pauses cleanly on `Paused` (preserving playback offset), and resets on `MainMenu`/`Won`/`Lost`/`RoundRestarted`.
  - Event-linked SFX for paper throw (`ProjectileLaunched`), impact (`DistractionCreated`), teacher alert (`InvestigationAlerted` with cooldown guard), UI clicks, pause toggle, win, and loss.
  - High-suspicion danger loop (`sfx_suspicion_danger.wav`) plays strictly while `Playing && Suspicion >= 70%`.
  - Global `M` mute toggle with live HUD/overlay `[M] AUDIO` / `[M] MUTED` badge.
- **Gameplay & Interactive UI:** State-driven `MainMenu`, `Paused`, `Won`, and `Lost` overlays with hoverable buttons, deterministic `ScoreCalculator`, live mouse aim reticle (`DrawAimReticle`), `CollisionService` AABB boundary clamping & 12-obstacle sliding, smooth angular teacher turning (`4.5 rad/s`), and grace-windowed suspicion tuning (`0.75s`).
- **Performance & Stability:** Unit-mesh geometry reuse across all 7 desks and 6 chairs, single-draw-call batched `UiRenderer` with `PixelFont5x7`, `MaxDeltaTimeSeconds = 0.1f` spike clamping, window/DPI resize & minimized `(0x0)` guards, and idempotent OpenGL/OpenAL resource disposal with constructor rollback.

---

## 6. Explicit Scope Exclusions & Limitations

The following features are **intentionally not implemented** in `v1.0`:
- **No textures, sprite sheets, or external font files** (procedural vertex-color geometry + `PixelFont5x7` only).
- **No alpha blending/transparency, dynamic lighting, shadows, day/night mode, parallax, or multi-pass shaders** (`Shaders/fragment.glsl` outputs opaque `vec4(vColor, 1.0)`).
- **No rigid-body physics, gravity, friction, bounce physics, or particle systems** (2D kinematic AABB collision only).
- **No multiple levels, difficulty selector, drag & drop, camera pan/zoom, or desk raycast vision occlusion.**
- **Full-viewport stretch on non-`5:3` resizes:** Classroom geometry scales across `GL.Viewport`, while `ClassroomLayout.TryScreenToWorld` and `UiRenderer` keep mouse aiming and UI text aligned dynamically.
