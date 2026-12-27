# Late Again! — Submission Evidence & Screenshot Checklist (M6-13 / M6-15 / M6-16)

All captured screenshots and terminal verification artifacts live under `docs/evidence/` using the exact filenames below. Items marked **`[x] Captured`** are already committed in `docs/evidence/`; items marked **`[ ] Pending`** list concrete capture steps to complete before final ZIP packaging.

---

## 1. Captured Evidence Present in `docs/evidence/`

| Status | Filename | Requirement Covered | Verified Content in Captured Image |
|---|---|---|---|
| **[x] Captured** | `docs/evidence/01_clean_build_and_gl_startup.png` | M1-01, M6-08, M6-11 | PowerShell run of `dotnet build --no-incremental` (`Build succeeded in 10.1s`) and `dotnet run` reporting `OpenGL Version: 3.3.0 - Build 31.0.101.2140` (`Intel(R) UHD Graphics`) and clean shader/scene/UI initialization. |
| **[x] Captured** | `docs/evidence/02_main_menu_screen.png` | M6-02 (Main Menu) | Centered `LATE AGAIN!` modal card (`2D CLASSROOM STEALTH GAME`, `[ENTER] START GAME`, `[ESC] EXIT GAME`) rendered over the classroom scene with `MAIN MENU` window title. |
| **[x] Captured** | `docs/evidence/03_classroom_playing_hud.png` | M2-05, M3-01..08, M5-09, M6-03 | Active `Playing` scene showing full classroom layout (door, window + cloud, blackboard, wall clock, 7 desks, 6 chairs, green/gold `TargetChair` + beacon, teacher & student) and top HUD (`SUSP 0%`, `PAPER 1/5` with 1 white + 4 spent pips, `TIME 00:24`, `SCORE 766`). |
| **[x] Captured** | `docs/evidence/07_seen_suspicion_feedback.png` | M4-08..12, M6-03, M6-06 | Detection & live suspicion rise in top HUD (`SUSP` green progress bar at `16%`, `!SEEN!` alert indicator, `PAPER 5/5` with 5 white pips, `TIME 00:01`, `SCORE 1406`). |
| **[x] Captured** | `docs/evidence/08_pause_overlay_frozen.png` | M5-11, M6-04 (Pause Screen) | Centered `GAME PAUSED` overlay freezing gameplay updates (`TIME 04:07   PAPER 0/5   SUSP 25%`, `[ESC] RESUME`, `[R] RESTART ROUND`, `[Q] EXIT GAME`). |
| **[x] Captured** | `docs/evidence/09_win_result_screen.png` | M5-10, M5-14, M6-05 (Win & Score) | Emerald-framed `SEAT REACHED - YOU WIN!` result screen (`FINAL SCORE: 665`, `TIME 00:35   MAX SUSP 57%   THROWS 4`, `[R / ENTER] PLAY AGAIN`, `[ESC] EXIT GAME`) with student on the target chair. |

---

## 2. Still-Pending Evidence Captures (Pre-Release / M6-13 & M6-15)

> **Capture Tip:** On Windows 10/11, press `Alt + PrtScn` (or `Win + Shift + S` window mode) to capture the active **Late Again!** window cleanly. Do not fabricate placeholder files; add each file below only when captured from an actual run.

| Status | Target Filename | Requirement Covered | Concrete Capture Steps |
|---|---|---|---|
| **[ ] Pending** | `docs/evidence/04_crouch_and_desk_collision.png` | M3-09, M3-10, M4-02..04 | Walk with `WASD` flush against a student desk (`Desk_R1C1`) and hold `Left Ctrl` to crouch while capturing. |
| **[ ] Pending** | `docs/evidence/05_paper_flight_midair.png` | M5-01..05 | Aim toward the blackboard/far wall, **Left Click**, and capture while the crumpled paper projectile is mid-flight. |
| **[ ] Pending** | `docs/evidence/06_teacher_investigating_distraction.png` | M5-06..08 | Capture within `2.5s` of a paper impact showing the projectile deactivated and the teacher oriented toward the impact location (`InvestigatingDistraction`). |
| **[ ] Pending** | `docs/evidence/07b_high_suspicion_danger_alert.png` | M6-06 (`>= 70%` Danger) | Stand in the teacher's `Scanning` cone until `SUSP` exceeds `75%` (`< 100%`) to capture the red `!DANGER!` HUD bar and pulsing crimson screen-edge borders. |
| **[ ] Pending** | `docs/evidence/10_lose_result_screen.png` | M4-14, M5-12, M6-05 (Lose) | Remain visible during `Scanning` until suspicion hits `100%` and capture the crimson `CAUGHT - GAME OVER!` result overlay. |
| **[ ] Pending** | `docs/evidence/11_second_pc_verification.txt` | M6-15 (Second PC Check) | Extract clean source ZIP (no `bin/` or `obj/`) on a second computer, run `dotnet --info`, `dotnet build --no-incremental`, and `dotnet run`, and save the console output showing the second GPU renderer. |
| **[ ] Pending** | `docs/evidence/12_resized_window_aiming.png` | M6-07 (Resize Alignment) | Resize window to `1280x720` (or maximized), aim cursor at the blackboard, Left Click to throw, and capture aligned trajectory + proportional HUD text. |
| **[ ] Pending** | `docs/evidence/13_git_log_and_pr_history.txt` | M0-04, M6-16 (Git Audit) | Run `git log --oneline --graph --decorate > docs/evidence/13_git_log_and_pr_history.txt` after merging the release PR into `main`. |

---

## 3. Final Pre-Submission Packaging Checklist (M6-16)

- [x] Verify `dotnet build --no-incremental` succeeds with `0 Warning(s)` and `0 Error(s)`.
- [x] Commit core screenshot evidence (`01`, `02`, `03`, `07`, `08`, `09`) under `docs/evidence/`.
- [ ] Capture remaining screenshots/logs (`10_lose_result_screen.png`, `11_second_pc_verification.txt`, `13_git_log_and_pr_history.txt`, and optional action shots `04`–`07b`, `12`).
- [ ] Export `docs/REPORT.md` to a **2–3 page PDF** (`LateAgain_Final_Report.pdf`) and verify page count and table legibility.
- [ ] Create the submission `.zip` archive and **verify it does NOT contain** `bin/`, `obj/`, `.git/`, or `.vs/`.
- [ ] Confirm official course registration (M0-05) and GitHub repository access permissions are active for instructors.
