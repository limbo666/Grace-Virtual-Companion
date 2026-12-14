# Changelog

All notable changes to **Grace Virtual Companion** are tracked here. Each development step bumps `<Version>` in `src/Companion.App/Companion.App.csproj`.

## [1.0.0.2] - 2026-12-14
- Converted all 6 Black ↔ Red outfit swap animations (`snap`, `jump`, `spin`).
- Added **Ctrl+Click** outfit force-switch with randomized swap animation + follow-up emote/reaction (persisted to `settings.json`).
- Added rare (`3%`) temporary autonomous outfit swap routine (1–2 routines in alternate outfit, then smoothly swaps back to user's selected outfit).
- Added autonomous `Stand → Squat → Yoga → Stand` flow and `PrependExitIfNeeded()` bridge before outfit swaps.

## [1.0.0.1] - 2026-12-14
- Switched to 4-part versioning (`1.0.0.x`) centered on its own line directly under the About screen logo.

## [1.0.0.0] - 2026-12-14
- Complete **Black** (`81` anchored animations) and **Red** (`79` anchored animations) WanGP sets at `200 / 280 / 380px` with world-space `(240, 795)` anchoring and zero-halo keying.
- Sealed state-machine transitions (`Stand`, `Hip`, `Crossed`, `Walk`/`Run`/`Turn 180`, `Phone`, `Bend`, `Side Lean`, `Hang Ledge`, `Floor Sit`/`Lean`/`Kneel`/`All Fours`/`Recline`/`Sleep`, `Yoga`, `Ledge Sit`, `Held`/`Freefall`/`Squat`) with full `PrependExitIfNeeded()` and `ForceAction()` bridges.
- Persistent user settings (`Outfit`, `Size`, `Auto-Roam`, `Walk Across Monitors`, `Land on Windows`, `Always on Top`).
- `12%` Auto-Roam chance (`8%` walk, `4%` run) with contiguous multi-monitor walking support.
- Custom Grace face icon (`app.ico`) and About dialog with version indicator.
