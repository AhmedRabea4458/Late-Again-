# Late Again! Fast-Track Backlog (v3.0)

Supersedes the schedule and branch targets of Development Backlog v2.0. Task scope, acceptance criteria and dependencies in v2.0 still apply.

| Deadline | Date |
|---|---|
| Submission | **Sunday 27 December 2026** (confirm the cut-off time) |
| Oral defense | **Monday 28 December 2026** |

## Completed: do not reopen

- **M1** (M1-01 to M1-10)
- **M2-01** and **M2-02** (PR #31, merged into `develop`)

Fix a real defect in this work through a new bug issue, not by reopening the task.

## Git workflow

- Branch from the latest `develop`. Open a PR back into `develop`. No direct commits to `develop` or `main`.
- Every PR has a summary, test evidence and one review. `develop` must build and run after each merge.
- "Done" means acceptance criteria verified and merged into `develop` (replaces "merged into main" in v2.0).
- Before submission, open a release PR from `develop` into `main`.
- Keep PRs small: one task or a few tightly linked tasks. Delete merged branches.

## Dependency rule

**M4-13 (Game State Manager) must be merged before M4-14 (lose) and M5-10 (win) start.**
M4-13 needs M2-03, so merge M2-03 first and M4-13 right after it, in its own PR.
M5-04 (throwing) also depends on M4-13.

## Owners

- **Member 1:** Graphics
- **Member 2:** Gameplay
- **Member 3:** Docs / QA

## Milestones

### MA: Animation and classroom scene (target: Friday 25 Dec)

| Owner | Tasks | Branch |
|---|---|---|
| Member 1 | M2-03, M2-04, M2-05, M3-01 to M3-08 | `feature/ma-scene` |
| Member 1 | M3-09, M3-10 (bounds, collision) | `feature/ma-collision` |
| Member 3 | M2-06 (frame-rate check) | `feature/ma-animation-qa` |

**Gate:** classroom, desks, chairs, target chair and both characters visible; three objects animate at different speeds using DeltaTime; player bounds and obstacle collision pass in all four directions.

### MB: Player, teacher and suspicion (target: Saturday 26 Dec, midday)

| Owner | Tasks | Branch |
|---|---|---|
| Member 2 | **M4-13 first** | `feature/mb-game-state` |
| Member 2 | M4-01 to M4-04 | `feature/mb-player` |
| Member 2 | M4-05 to M4-09 | `feature/mb-teacher-vision` |
| Member 2 | M4-10 to M4-12, then M4-14 | `feature/mb-suspicion` |

**Gate:** WASD and crouch work; teacher cycles Teaching and Scanning; suspicion rises (slower when crouched) and recovers; 100% triggers Lost once.

### MC: Paper distraction and game flow (target: Saturday 26 Dec, night)

| Owner | Tasks | Branch |
|---|---|---|
| Member 1 | M5-01, M5-02 (projectile object, mouse mapping) | `feature/mc-projectile-base` |
| Member 2 | M5-03 to M5-08 (aim, throw, impact, investigate) | `feature/mc-paper` |
| Member 2 | M5-10, M5-12 (win, restart) | `feature/mc-game-flow` |
| Member 3 | M5-09, M5-11, M5-13, M5-14 (supply, pause, timer, score) | `feature/mc-round-systems` |

Merge order inside MC: M5-09, M5-10 and M5-11 before M5-12; M5-09, M5-10 and M5-13 before M5-14.

**Gate:** a full round can be won and lost; paper throw makes the teacher investigate; pause, restart, timer and score behave correctly.

**Feature freeze: end of Saturday.** Only bug fixes, docs and packaging after this.

### MD: UI, QA and release (target: Sunday 27 Dec)

| Owner | Tasks | Branch |
|---|---|---|
| Member 3 | M6-01 to M6-06 (UI) | `feature/md-ui` |
| Member 1 | M6-07, M6-08 (resize, cleanup) | `feature/md-stability` |
| Member 3 | M6-09 (full test plan) | `test/md-gameplay` |
| All | M6-10 (each fixes own area) | `fix/md-<short-name>` |
| Member 3 | M6-11 to M6-13 (README, report, evidence) | `docs/md-submission` |
| All, led by Member 3 | M6-14 to M6-16 (rehearsal, second PC, package) | `release/v1.0` |

Start early to avoid a Sunday pile-up: M6-01 (needs only M1 and M2-02) and the M6-12 report draft.

Sunday order: M6-09, M6-10, M6-11 to M6-13, M6-15, M6-14, release PR, M6-16. Rehearse again before the defense on Monday.

**Gate:** no blocking bug; builds and runs on a second computer; README, 2 to 3 page PDF report, screenshots and ZIP (no `bin`/`obj`) ready; GitHub link accessible; every member can explain the whole project.

Also verify M0-05 (official project registration and approval) before submitting.

## Deferred: M7 Bonus

B-01 to B-12 are deferred. Do not start them before submission.

## Workload and risk

Estimates are summed from v2.0 and exclude M6-10 bug fixing.

| Owner | Tasks | Focused hours |
|---|---|---|
| Member 1 | 17 | 23 to 39 |
| Member 2 | 22 | 30 to 42 |
| Member 3 | 18 | 22 to 32 |

This is very tight for the time left. Check progress each evening. Changes from v2.0 ownership, to balance load: Member 1 takes M3-09, M3-10, M5-01, M5-02, M6-07, M6-08; Member 3 takes M2-06, M5-09, M5-11, M5-13, M5-14.

If behind, simplify visuals and UI polish first (M4-03, M6-06, menu styling). Do not drop M5-09 or M5-13: scoring (M5-14) depends on them.
