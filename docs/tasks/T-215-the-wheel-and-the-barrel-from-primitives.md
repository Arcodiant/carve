---
description: >-
  samples/wheel.carve and samples/barrel-turned.carve built from a cylinder by rotate, delete, extrude, mirror and a symmetric scale, seen in scenario-shapes and kept equal by content to what it builds
---
# T-215 — The wheel and the barrel from primitives

**Status:** In Progress

**Pri:** P1

**Milestone:** M-10

**Batch:** — (standalone)

**Depends on:** T-209, T-210, T-211, T-212, T-213

**Verify:** core-unit, server-unit, scenario-shapes

## Goal

The milestone's content: a wheel and a barrel built almost entirely from a primitive and the new edits, through the
tools, seen, saved and kept as samples.

## Scope

- **The agreed sketch (2026-11-25), as built through the tools in `SamplesStage.cs`** (one line in `ShapesStages.cs`):
  - **Wheel** (mesh `Wheel`, axis X, radius 0.35, width 0.12, 16 sides):
    1. `primitive cylinder` radius 0.35, height 0.06, segments 16: 32 v, 18 f.
    2. `rotate` 90° about z, pivot the origin (exact, T-210).
    3. `move` every vertex +0.03 along x, so the half spans x 0..0.06.
    4. `delete` the cap at x = 0: 32 v, 17 f.
    5. `extrude` the outer cap with inset 0.22 and distance 0.04, the hub boss: 48 v, 33 f.
    6. `mirror` axis x at 0, welding the 16 vertices on the plane: 80 v, 66 f, closed.
    7. `unwrap`.
  - **Barrel** (mesh `Barrel`, radius 0.36, height 1, 16 sides, 4 bands):
    1. `primitive cylinder` rings 4: 80 v, 66 f.
    2. `scale` ring 2 by `[1.17, 1, 1.17]`, the bulge.
    3. `scale` ring 1 by `[1.06, 1, 1.06]` with `symmetric: "y"`, so ring 3 follows.
    4. `unwrap`.
  - Both end with `check` silent and closed.
- **Work it first in Core:** a Core test (`tests/Carve.Core.Tests/ShapeSamplesTests.cs`) builds both through the Core
  APIs and holds the counts above. If a count is off, bring it to the person before going on.
- **Samples:** `samples/wheel.carve` and `samples/barrel-turned.carve`, written by `CarveFile.Write`.
  - The Core test keeps them equal by content to what it builds.
  - The scenario saves both into its run folder and compares them with the samples copied beside it, as the Uvs
    scenario does. It reopens them and checks that the frames are byte-identical.
- **Frames:**
  - The wheel from front (+Z), side (+X) and three-quarter, the wireframe with the mirrored faces highlighted, and the
    checker look after the unwrap.
  - The barrel from front, top and three-quarter, the wireframe with rings 1 and 3 highlighted, and the checker look.
  - A six-view sheet of both.
  - Every frame has a positive pixel check and guards from T-213's shared rules. The coloured faces (one per sample at
    a known +X+Z place) make a mirrored camera fail.
- **A symmetric frame pair:** the barrel before and after step 3, with the bulge measured in pixels on both sides.
- **Breaks on the scenario side:** `CARVE_SHAPES_BREAK` gains `asym` (the barrel predicted with ring 3 unscaled) and
  `hub` (the wheel predicted unmirrored). Each fails at its own check.
- **`README.md`**: both samples in the samples list, and the wheel's seven calls as a worked sequence run as written,
  since the scenario runs them.
- **`CLAUDE.md`** layout table: the `Carve.Scenario.Shapes` row (T-213 adds it; this task finishes the sample part)
  and the two samples in the `samples/` row.

## Notes

- Add `scenario-shapes` (created by T-213) to this file's `**Verify:**` line in the first commit, once T-213 has landed: lint refuses a suite that does not exist yet.

- **The sketch and its counts were agreed by the person at planning** (2026-11-25). A change to a step or a number goes
  back to the person.
- If `check` warns on either sample after its unwrap, bring the warning back; do not change the steps to silence it.
- Placeholder content: until this task lands, each tool's worked examples (T-209 to T-212) are the content the
  mechanic arrives with. This task has to come after every mechanic it uses.
- Look work: plan a separate frame-review agent.

### Hand-off

*Model: Sonnet (claude-sonnet-5-5). Stopped at a question, about 35 tool calls in, no frame opened.*

- **Done.** `tests/Carve.Core.Tests/ShapeSamplesTests.cs` builds both through Core and holds every count of the sketch (wheel 32/18, 32/17, 48/33, 80/66; barrel 80/66, ring 3 follows ring 1); no count was off, `MeshHealth` is silent on both. `samples/wheel.carve` and `samples/barrel-turned.carve` are written from that build (`CARVE_WRITE_SHAPE_SAMPLES=1` rewrites them) and the test holds them equal. `scenarios/Carve.Scenario.Shapes/SamplesStage.cs` (one line in `ShapesStages.cs`, both samples copied beside the scenario in the csproj, both added to the suite's inputs in `tests.json`, `scenario-shapes` on `Verify:`) builds both through the tools with each step's counts, checks all 80 vertices of each against positions worked in the scenario (hub radius `0.35 - 0.22 / cos(pi/16)`), and takes 13 frames plus two sheets' worth: wheel front/side/three-quarter/wireframe (mirrored edges orange)/checker/sheet, barrel bulge-before/bulge-after (silhouette probed on both sides at rings 1 and 3)/front/top/three-quarter/wireframe (rings 1 and 3 orange)/checker/sheet; then save, reopen (frame byte-identical) and compare with the sample by content. `hub` and `asym` breaks are in the stage via `ShapesPlan.Is`.
- **Run.** `pwsh scripts/run-scenario.ps1 shapes` (run folder `artifacts/scenarios/shapes/1`): every check passes except the wireframe line rule on the barrel (below). The wheel is clean.
- **The question.** T-213's wireframe rule (Shed's `Line` on a fifth of an edge, edges at least 24 px long and at least 5 px across on both axes) fails on `barrel-wireframe` from [0.6, 0.5, 1]: plain edge 64-79 (peak 212, Edge is 237). From [0.6, 0.9, 1] six stretches fail (orange peaks 195 and 228, plain 210 and 212). The stretches are 5 to 9 px long and near-axis-aligned (about 3 px across the short axis), so a line keeps one sub-pixel offset along them. The fix I wanted is to run `Line` once over the whole stretch 0.1 to 0.9 of each facing edge instead of four fifths. That is looser than T-213's rule, so I did not land it. Options for the person: (a) accept whole-edge `Line` for this stage; (b) keep the fifths and skip stretches under some pixel size across (a new threshold); (c) a different view chosen so no such edge is long enough. The stage as committed has T-213's fifths and the [0.6, 0.5, 1] view, so it fails on that one note.
- **Left.** Settle the question and make `verify` clean; README (both samples in the list, the wheel's seven calls as a worked sequence: primitive, rotate, move, delete, extrude, mirror, unwrap, as written in `SamplesStage.cs`); CLAUDE.md (`Carve.Scenario.Shapes` row gains `SamplesStage.cs`, the samples and the `hub`/`asym` breaks; `samples/` row gains both samples); run `cairn task T-215 verify` / `cairn test artifacts scenario-shapes`; frame review by a subagent; the `hub` and `asym` breaks run once each to see them fail at their own check; `### As built`; `cairn lint`; `finish`.
- **Surprising.** `render` draws a face highlight only in the normals look, so the wireframe highlights the mirrored faces' edges instead (`highlight.edges`). Each build starts with `clear` so one mesh is in the model at a time, so the six-view sheet is one per sample, not one sheet of both. The samples are saved uncoloured; the scenario colours one face after building and compares by content (vertices, faces, UVs, seams) only. The wheel keeps a tombstone at face 17, so the checker look reads a live-only copy of the mesh (`LiveAsync`).

**Second stop (Sonnet, claude-sonnet-5-5, about 19 more tool calls, no frame opened).** The filter's answer (skip a fifth under 5 px across on either screen axis, Shed's `Line` unchanged on the rest, guard: every whole-qualifying edge keeps one checked fifth, rings 1 and 3 keep checked orange) is coded in `SamplesStage.WireframeAsync` (skip, per-edge guard, per-ring guard, a `fifths skipped` line in the log), but it **fails its own guard**: `cairn task T-215 verify` gives 62 failures, 38 on `barrel-wireframe` and 21 on `wheel-wireframe` ("edge N qualifies whole but no fifth of it was checked"), plus "no checked orange stretch" on both rings 1 and 3 and "no highlighted stretch was checked". A fifth of an edge that is 24-60 px long is 5-12 px long, so under 5 px on the short screen axis is nearly every fifth; the rule as worded removes the whole check, not the few anti-aliased stretches. Primitives stage not affected (the change is in `SamplesStage` only; `ShapesChecks.cs` untouched). Needs a decision on the rule, not a number I should pick (a smaller across threshold, 2-3 px, or the whole-stretch `Line`, or a different view); I did not land either. Left as in the first stop, plus this.

**Third stop (Sonnet, claude-sonnet-5-5, about 9 tool calls, no frame opened).** The filter's angle rule is coded in `SamplesStage.NearAxis` (fifth skipped when its on-screen angle is under atan(5/24), 11.8 deg, of either screen axis; edge guard counts only edges that are not near-axis whole; ring guards kept; log line gains `edges skipped`). Measured in `barrel-wireframe` (view [0.6, 0.5, 1]): 19 edges skipped whole, 76 fifths skipped, 20 highlighted fifths checked; `wheel-wireframe`: 10 edges, 40 fifths, 112 highlighted fifths checked. Guards: the "qualifies whole" note and the ring 1/3 note no longer fire, **but confirmation 1 fails**: plain edge 64-79, stretch 0.7 to 0.9, from <334.90, 139.62> to <329.32, 141.43> (dx 5.59, dy 1.81) is at 17.9 deg, outside the 11.8 deg limit, so it is checked and fails (closest pixel 212 against Edge 237). That is the one remaining failure (`verify`: 1 check failed). The other five earlier stretches (view [0.6, 0.9, 1], orange 195/228, plain 210/212) now pass or are skipped; I did not measure their angles individually. Needs a decision on the rule; I picked no other number. Left as before (README, CLAUDE.md rows, frame review, hub/asym breaks, As built, lint, finish).
