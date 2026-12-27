# Late Again! — Final Technical Project Report

**Course:** IT381 – Computer Graphics (December 2026)  
**Project:** *Late Again!* — 2D Classroom Stealth Game  
**Technology Stack:** C# (.NET 9.0) · OpenTK 4.8.2 · OpenGL 3.3 Core Profile · GLSL 330 Core

---

## 1. Objective & Core Gameplay Loop

*Late Again!* is an interactive 2D computer graphics and stealth game developed in C# using OpenTK 4.8.2 and a custom OpenGL 3.3 Core Profile pipeline without external game engines, sprite textures, or UI middleware. All characters, classroom furniture, environmental animations, projectiles, and HUD/menu text are constructed procedurally from 2D geometric primitives (triangles, triangle fans, lines, line loops, and midpoint ellipses) shaded with per-vertex RGB colors and transformed on the GPU via $3 \times 3$ homogeneous matrices.

**Gameplay Loop:**
1. **Start (`MainMenu` $\rightarrow$ `Playing`):** The player spawns just inside the back-left classroom door `(-0.83, 0.20)` and must reach the highlighted empty green/gold target chair `(0.50, -0.63)` at the back-right corner.
2. **Navigate & Stealth:** Using `WASD` movement (clamped to playable floor bounds and resolved against 12 solid desk/chair obstacles) and `Left Ctrl` crouching (`0.6x` speed, `60%` lower suspicion gain), the player advances along classroom aisles.
3. **Teacher Observation Cycle:** At the front of the room, the teacher alternates between **Teaching** (`3.0s`, facing the blackboard) and **Scanning** (`4.0s`, sweeping three forward-classroom vision directions within range `1.1` world units). When the student is inside the active vision half-plane, the Suspicion Meter `[0, 100]` rises (`10%/s` standing, `4%/s` crouching); when unseen, suspicion recovers at `25%/s`.
4. **Paper Distraction:** Aiming with the mouse and pressing **Left Click** launches one of `5` crumpled paper projectiles (`1.35` units/s). Upon hitting the first desk, chair, blackboard, window, door, or wall, the projectile deactivates and emits a `DistractionEvent`, pulling the teacher into **Investigating Distraction** (`2.5s`) oriented toward the impact location before resuming the interrupted cycle.
5. **Resolution & Scoring (`Won` / `Lost`):** Touching the target chair triggers `Won`; reaching `100%` suspicion triggers `Lost`. `ScoreCalculator` computes the deterministic round score once, and the player can restart (`R` / `Enter` / mouse click) or exit cleanly (`Esc` / `Q`).

---

## 2. Architecture & Key Design Decisions

### 2.1 Strict Separation of Simulation and Side-Effect-Free Rendering
Every time-dependent component implements `IUpdatable.Update(float deltaTime)`. In `Game.OnUpdateFrame`, OpenTK's `FrameEventArgs.Time` (seconds) is validated and clamped to `MaxDeltaTimeSeconds = 0.1f` to prevent physics tunneling during window drags or debugger pauses. `GameScene.Update` runs strictly when `GameStateManager.IsPlaying` is `true`, freezing all movement, timers, projectiles, and animations automatically during `MainMenu`, `Paused`, `Won`, and `Lost`. Conversely, `GameScene.Render` and `GameUiOverlay.Render` are purely read-only: they upload `uModel` matrices and issue `GL.DrawArrays` calls in an explicit 8-layer back-to-front painter's order without mutating gameplay state.

### 2.2 Homogeneous 2D Transformations & World Coordinate Alignment
`Transform2D` authors row-vector $3 \times 3$ affine matrices (`Translation`, `Rotation`, `Scale`, `ReflectionX/Y`, `Shear`, `Compose`, and pivoted `Around(pivot, transform)`). Uploading OpenTK's row-major `Matrix3` via `GL.UniformMatrix3(..., transpose: false, ref matrix)` loads rows as GLSL columns, so `uModel * vec3(aPosition, 1.0)` in `vertex.glsl` evaluates the exact same transformation order (`localScale * localRotation * worldTranslation`) as `Vector3.TransformRow` on the CPU without manual transposes. Classroom world space aligns 1:1 with NDC `[-1, 1]^2`, allowing `ClassroomLayout.TryScreenToWorld` to map live `ClientSize` mouse coordinates directly to world targets across arbitrary window resizes and guarding `(0, 0)` minimized surfaces safely.

### 2.3 Reusable GPU Meshes & Zero-Texture Vertex-Color UI/HUD
- **Instanced Unit Meshes:** `DeskRenderer` and `ChairRenderer` upload normalized unit-space meshes `[-0.5, +0.5]^2` once and render all 7 desks and 6 chairs by composing per-instance `Scale` and `Translation` matrices.
- **Three Multi-Speed Scene Animations:** `WindowCloudRenderer` (`0.075` units/s linear translation), `WallClockRenderer` (`1.60` rad/s & `0.22` rad/s pivoted hand rotations), and `TargetChairBeaconRenderer` (`3.80` rad/s pulsing floor ring + bobbing chevron) demonstrate frame-rate independent `DeltaTime` animation.
- **Single-Draw-Call 2D UI (`UiRenderer` + `PixelFont5x7`):** Rather than introducing font/texture dependencies or altering GLSL shaders, `UiRenderer` batches panels, borders, dynamic progress bars, hoverable buttons, high-suspicion perimeter warning strips, and a custom 5×7 bitmap glyph table into one `DynamicDraw` VAO/VBO drawn in a single `PrimitiveType.Triangles` call per frame. Transition-frame input gating in `Program.cs` prevents Left-Click menu actions (`START`, `RESUME`, `RESTART`) from leaking a paper throw into gameplay.

### 2.4 Idempotent OpenGL Resource Lifecycle
Across `Game`, `GameScene`, `UiRenderer`, and all 9 scene renderers (1 `ShaderProgram` + 32 `Geometry` VAO/VBO pairs), multi-resource constructors wrap allocations in `try / catch { Dispose(); throw; }` to prevent partial-initialization leaks. On shutdown, `Game.ReleaseGraphicsResources` unbinds active `VAO`, `VBO`, and `Program` bindings while the OpenGL context is current and disposes every owned resource once, guarded by `_graphicsResourcesReleased`.

---

## 3. Milestone & Pull Request Integration Summary

Development followed a feature-branch Pull Request workflow into `develop` across Milestones M1–M6 (Fast-Track MA–MD):

| Milestone / Phase | PRs / Commits | Integrated Capabilities |
|---|---|---|
| **M1 – OpenGL Foundation** | PRs **#17–#23** | OpenGL 3.3 Core window, `ShaderProgram`, `Geometry` (VAO/VBO), `PositionColorLayout`, primitive modes, line/circle/midpoint-ellipse generators. |
| **M2 / MA – Math, Scene & Collision** | PRs **#30–#33** | `Transform2D` utilities & `uModel` vertex shader (`#30`, `#31`), `DeltaTime` loop & `IUpdatable`, `ClassroomLayout`, background/furniture/character renderers, 3 `DeltaTime` animations (`#32`), `CollisionService` 4-wall bounds & 12-obstacle sliding (`#33`). |
| **M4 / MB – State, Player & Teacher** | PRs **#34–#37** | `GameStateManager` (`#34`), `PlayerInputController` & `PlayerController` WASD/facing/crouch (`#35`), `TeacherController` state machine & `PlayerVisibilityDetector` (`#36`), `SuspicionController` crouch modifier, recovery & 100% Lose trigger (`#37`). |
| **M5 / MC – Paper & Round Flow** | PRs **#38–#41** | `PaperProjectile`, renderer & resize-safe `TryScreenToWorld` (`#38`), `PaperThrowController`, `DistractionEvent` & teacher investigation (`#39`), 5-paper supply, `Esc` pause, `GameplayTimer` & `ScoreCalculator` (`#40`), `WinConditionController` & full round restart (`#41`). |
| **M6 / MD – Stability, UI & QA** | PRs **#42, #43**, `cc7ea06` | **PR #42** (`feature/md-stability`): window/DPI resize & minimized `(0x0)` guards, `VerifyResizeAlignment`, idempotent OpenGL cleanup. **PR #43** (`feature/md-ui-hud`): `PixelFont5x7`, `UiRenderer`, `GameUiOverlay` (`MainMenu`, top HUD, high-suspicion edge alert, `Paused`, `Won`/`Lost`). **Commit `cc7ea06`**: M6-09 gameplay smoke verification baseline. |

---

## 4. Verification, Evidence Status & Gameplay Test Matrix (M6-09 / M6-13)

Runtime testing on Windows (`Intel(R) UHD Graphics`, `OpenGL 3.3.0 - Build 31.0.101.2140`) and five embedded deterministic suites (`Transform2DChecks.RunAll`, `CollisionService.RunSelfChecks`, `PaperThrowController.RunSelfChecks`, `ScoreCalculator.RunSelfChecks`, `GameScene.VerifyResizeAlignment`) verify the core gameplay scenarios:

| # | Scenario | Evidence / Verification Status |
|---|---|---|
| 1 | Clean Build & OpenGL 3.3 Startup | **Captured:** `docs/evidence/01_clean_build_and_gl_startup.png` (`0` warnings/errors, OpenGL 3.3.0 initialized). |
| 2 | Main Menu & Safe Round Start | **Captured:** `docs/evidence/02_main_menu_screen.png` (`LATE AGAIN!` menu card & start/exit controls). |
| 3 | Classroom Scene, HUD & Paper Supply | **Captured:** `docs/evidence/03_classroom_playing_hud.png` (`SUSP 0%`, `PAPER 1/5`, `TIME 00:24`, `SCORE 766`). |
| 4 | Detection & Suspicion Feedback | **Captured:** `docs/evidence/07_seen_suspicion_feedback.png` (`!SEEN!`, `16%` green meter, `PAPER 5/5`); `>= 70%` `!DANGER!` screenshot pending capture. |
| 5 | Pause Overlay & State Freeze | **Captured:** `docs/evidence/08_pause_overlay_frozen.png` (`GAME PAUSED`, frozen `TIME 04:07`, `PAPER 0/5`, `SUSP 25%`). |
| 6 | Target Chair Win & Final Score | **Captured:** `docs/evidence/09_win_result_screen.png` (`SEAT REACHED - YOU WIN!`, `FINAL SCORE: 665`, `TIME 00:35`, `MAX SUSP 57%`, `THROWS 4`). |
| 7 | Crouch, Collision, Throw & Lose Captures | Verified in M6-09 smoke run & deterministic self-checks; dedicated `Lost` (`100%` suspicion), mid-air throw/investigation, resize, second-PC (`M6-15`), and final `git log` screenshots remain pending in `docs/EVIDENCE_CHECKLIST.md`. |

---

## 5. Known Issues, Limitations & Release Packaging

### Known Limitations
- **Teacher Facing/Position Snap:** Returning from `InvestigatingDistraction` to `_resumeState` or stepping between discrete `Scanning` directions snaps `FacingDirection` and `Position` immediately rather than interpolating smoothly. During center scan `(0, -1)`, the side-view teacher sprite remains oriented horizontally while `VisionDirection` points `-Y`.
- **Unoccluded Half-Plane Vision:** Detection uses radial distance and dot-product hemisphere without desk raycast shadowing; rendered vision cones (`B-05`) were deferred per the M7 bonus freeze.
- **Aspect Stretch & Opaque UI:** Non-`5:3` window sizes stretch world geometry across the full viewport (while preserving exact mouse-to-world aiming), and modal UI cards use opaque vertex colors (`alpha = 1.0`).

### Release Packaging Notes (M6-15 & M6-16)
1. Complete remaining pending captures listed in `docs/EVIDENCE_CHECKLIST.md` (`Lost` screen, second-PC log, final `git log`) without fabricating placeholder files.
2. Confirm clean build: `dotnet build --no-incremental` (`0 Warning(s)`, `0 Error(s)`), and verify execution on a second Windows PC with .NET 9 and OpenGL 3.3+ drivers (M6-15).
3. Produce the submission `.zip` from a clean source tree **strictly excluding** `bin/`, `obj/`, `.git/`, and `.vs/`, while including source code (`Program.cs`, `GameState*.cs`, `Graphics/`, `Scene/`, `UI/`, `Shaders/`), `LateAgain.csproj`, `README.md`, the exported 2–3 page PDF report, and `docs/evidence/`.
