# Late Again! — Final Technical Project Report (v1.0)

**Course:** IT381 – Computer Graphics (December 2026)  
**Project:** *Late Again!* — 2D Classroom Stealth Game  
**Technology Stack:** C# (.NET 9.0) · OpenTK 4.8.2 · OpenGL 3.3 Core Profile · GLSL 330 Core · OpenAL / WinMM

---

## 1. Objective & Core Gameplay Loop

*Late Again!* is an interactive 2D classroom stealth game built in C# with OpenTK 4.8.2 and a custom OpenGL 3.3 Core Profile pipeline—with no external game engines, sprite textures, or UI middleware. All characters, classroom furniture, environmental animations, projectiles, and HUD/menu text are constructed procedurally from 2D geometric primitives shaded with per-vertex RGB colors and transformed via $3 \times 3$ homogeneous matrices.

**Gameplay Loop:**
1. **Start (`MainMenu` $\rightarrow$ `Playing`):** The student spawns inside the back-left classroom door `(-0.83, 0.20)` and must reach the empty green/gold target chair `(0.50, -0.63)` at the back-right corner.
2. **Navigate & Stealth:** Using `WASD` movement (clamped to playable floor bounds and resolved against 12 solid desk/chair obstacles) and `Left Ctrl` crouching (`0.6x` speed, reduced suspicion rate), the player navigates classroom aisles.
3. **Teacher Observation & Smooth Turning:** At the front of the room, the teacher alternates between **Teaching** (`3.0s`) and **Scanning** (`4.0s`), smoothly rotating (`4.5 rad/s`) across three forward-classroom vision sectors within range `1.1` world units. When visible, suspicion rises (`30%/s` standing, `12%/s` crouching); after leaving sight, a `0.75s` grace window holds before gentle decay (`6%/s`).
4. **Paper Distraction:** Aiming the dynamic crosshair reticle with the mouse and pressing **Left Click** launches one of `5` crumpled paper projectiles (`1.35` units/s). On first obstacle/wall impact, the projectile deactivates and emits a `DistractionEvent`, pulling the teacher into **Investigating Distraction** (`2.5s`) before resuming the interrupted cycle.
5. **Resolution & Scoring (`Won` / `Lost`):** Reaching the target chair triggers `Won`; reaching `100%` suspicion triggers `Lost`. `ScoreCalculator` computes the deterministic round score once, and the player can restart (`R` / `Enter` / button click) or exit cleanly (`Esc` / `Q`).

---

## 2. Architecture & Key Engineering Decisions

### 2.1 Separation of Simulation and Side-Effect-Free Rendering
Every time-dependent component implements `IUpdatable.Update(float deltaTime)`. `Game.OnUpdateFrame` reads OpenTK's `FrameEventArgs.Time` (seconds) and clamps extreme spikes to `MaxDeltaTimeSeconds = 0.1f`. `GameScene.Update` executes strictly while `GameStateManager.IsPlaying` is `true`, automatically freezing gameplay during `MainMenu`, `Paused`, `Won`, and `Lost`. Conversely, `GameScene.Render` and `GameUiOverlay.Render` are purely read-only: they upload `uModel` matrices and issue `GL.DrawArrays` calls in an 8-layer back-to-front painter's order.

### 2.2 Homogeneous 2D Transformations & Coordinate Alignment
`Transform2D` defines row-vector $3 \times 3$ affine matrices (`Translation`, `Rotation`, `Scale`, `ReflectionX/Y`, `Shear`, `Compose`, and pivoted `Around`). Uploading OpenTK's row-major `Matrix3` via `GL.UniformMatrix3(..., transpose: false, ref matrix)` loads rows as GLSL columns, so `uModel * vec3(aPosition, 1.0)` in `Shaders/vertex.glsl` matches `Vector3.TransformRow` on the CPU without manual transposes. World space aligns 1:1 with NDC `[-1, 1]^2`, allowing `ClassroomLayout.TryScreenToWorld` to map live `ClientSize` mouse coordinates accurately across window resizes while guarding `(0, 0)` minimized surfaces.

### 2.3 Geometry Reuse, Batched Vertex-Color UI & Idempotent Cleanup
- **Reusable Unit Meshes:** `DeskRenderer` and `ChairRenderer` upload normalized unit-space meshes once and draw all 7 desks and 6 chairs via per-instance `uModel` transforms.
- **Multi-Speed `DeltaTime` Animations:** `WindowCloudRenderer` (`0.075` units/s translation), `WallClockRenderer` (`1.60` / `0.22` rad/s pivoted rotations), and `TargetChairBeaconRenderer` (`3.80` rad/s pulsing ring + bobbing chevron).
- **Single-Draw-Call 2D UI (`UiRenderer` + `PixelFont5x7`):** Batches panels, borders, progress meters, hoverable buttons, high-suspicion edge warning bars, aim reticle, mute badge, and a procedural 5×7 bitmap glyph table into one `DynamicDraw` VAO/VBO drawn per frame with zero texture assets.
- **Idempotent GPU & Audio Cleanup:** Multi-resource constructors roll back allocations via `try / catch { Dispose(); throw; }`. `Game.ReleaseGraphicsResources` unbinds active `VAO`, `VBO`, and `Program` bindings while the OpenGL context is current and disposes `AudioManager`, `GameUiOverlay`, `GameScene`, and `ShaderProgram` exactly once.

### 2.4 Sound & Multimedia Bonus (`Audio/AudioManager.cs`)
- Uses OpenTK's built-in `OpenTK.Audio.OpenAL` as primary backend, with an automatic built-in Windows `winmm.dll` (`waveOut`) multi-voice fallback when native `openal32.dll` is absent, and a silent no-op fallback if hardware or files are missing.
- Resolves WAV files relative to `AppContext.BaseDirectory` under `assets/audio/` (case-insensitive matching) copied by `LateAgain.csproj` (`Assets\**\*`). Includes a built-in PCM16 WAV decoder (supporting 8/16/24/32-bit PCM and 32-bit float; downsamples `> 48 kHz` rates such as `sfx_win.wav` to `48 kHz`).
- Loops `bgm_loop.wav` during `Playing`, **pauses preserving offset** during `Paused`, and resets on `MainMenu`/`Won`/`Lost`/`RoundRestarted`.
- Loops `sfx_suspicion_danger.wav` strictly while `Playing && Suspicion >= 70%`, plays one-shot event-linked SFX (`ProjectileLaunched`, `DistractionCreated`, cooldown-guarded `InvestigationAlerted`, UI click, pause toggle, win, loss), and supports global `M` mute toggle with a live HUD/overlay `[M] AUDIO` / `[M] MUTED` badge.

---

## 3. Scope Honesty: Implemented vs. Excluded Features

| Area | Implemented / Partial in `v1.0` | Explicitly Not Implemented (Do Not Claim) |
|---|---|---|
| **Animation** | Multi-speed compound `DeltaTime` motion (cloud, clock, beacon), smooth teacher angular turning (`4.5 rad/s`). | Keyframes, Bezier curves, sprite sheets, skeletal hierarchies. |
| **Interaction & UI** | Interactive `MainMenu`/`Paused`/`Won`/`Lost` screens, hover buttons, deterministic `ScoreCalculator`, mouse-to-world aim reticle. | Multiple levels, difficulty selector, drag & drop, camera pan/zoom. |
| **Physics & Collision** | 2D kinematic AABB boundary clamping (`PlayableBounds`) and axis-separated sub-stepped sliding against 12 obstacles + first-hit projectile impact. | Gravity, acceleration/friction, bouncing physics, particle systems, weather. |
| **Visual Effects** | Per-vertex RGB interpolation, pulsing high-suspicion perimeter alert strips. | Textures/sprites, alpha blending/transparency, dynamic lighting, shadows, day/night, parallax, advanced shaders. |
| **Sound & Multimedia** | OpenAL + WinMM + silent fallback, BGM loop with pause/resume offset, danger loop (`>= 70%`), event-linked SFX, `M` mute toggle + badge. | Positional 3D HRTF audio, volume slider UI. |
| **Performance & Stability** | Unit-mesh reuse (13 furniture instances), single-draw-call batched UI, `MaxDeltaTimeSeconds = 0.1f`, resize/minimize guards, idempotent disposal. | GPU instanced drawing (`glDrawArraysInstanced`), frustum culling. |

---

## 4. Milestone Integration & Verification Summary

- **PR Integration Path:** M1 OpenGL foundation (**#17–#23**), M2/MA math, scene & collision (**#30–#33**), M4/MB state, player, teacher & suspicion (**#34–#37**), M5/MC paper distraction & round flow (**#38–#41**), M6/MD stability & idempotent cleanup (**#42**), vertex-color UI/HUD (**#43**), gameplay verification & docs (**#44** / `docs/md-submission`), teacher/suspicion/reticle polish (`fix/md-teacher-suspicion-reticle`), and audio bonus (`feat/md-audio-bonus`) integrated into `release/v1.0`.
- **Verification & Evidence:** Clean build verified via `dotnet build --no-incremental` (`0 Warning(s)`, `0 Error(s)`). Core runtime screenshots are stored under `docs/evidence/` (clean build & OpenGL 3.3.0 startup on `Intel(R) UHD Graphics`, Main Menu, Playing HUD, `!SEEN!` suspicion feedback, Pause overlay, and Win screen); remaining captures (`Lost`, second-PC check, final `git log`) are tracked honestly in `docs/EVIDENCE_CHECKLIST.md`.
- **Release Packaging (M6-16):** Export this report to a 2–3 page PDF and package the clean source tree **excluding** `bin/`, `obj/`, `.git/`, and `.vs/`, ensuring `assets/audio/` and `Shaders/` are included.
