---
description: >-
  samples/wheel.carve and samples/barrel-turned.carve built from a cylinder by rotate, delete, extrude, mirror and a symmetric scale, seen in scenario-shapes and kept equal by content to what it builds
---
# T-215 — The wheel and the barrel from primitives

**Status:** Done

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

### As built

*Model: Sonnet (claude-sonnet-5-5), over three hand-off stops and a final stretch.*

- `tests/Carve.Core.Tests/ShapeSamplesTests.cs` builds both through Core and holds every count of the sketch; `samples/wheel.carve` and `samples/barrel-turned.carve` are written from it (`CARVE_WRITE_SHAPE_SAMPLES=1` rewrites them) and held equal by content. `scenarios/Carve.Scenario.Shapes/SamplesStage.cs` (one line in `ShapesStages.cs`) builds both through the tools with each step's counts, checks all 80 vertices of each against positions worked in the scenario, takes the wheel frames (front, side, three-quarter, wireframe with the mirrored edges orange, checker, sheet) and the barrel frames (bulge before and after, front, top, three-quarter, wireframe with rings 1 and 3 orange, checker, sheet), then saves, reopens (frame byte-identical) and compares with the sample by content. `render` draws a face highlight only in the normals look, so the wireframe highlights the mirrored faces' edges (`highlight.edges`). Each build starts with `clear`, so the six-view sheet is one per sample. The samples are saved uncoloured; one face is coloured after building and the comparison is by content (vertices, faces, UVs, seams). The wheel keeps a tombstone at face 17, so the checker look reads a live-only copy (`LiveAsync`).
- **Wireframe line rule, decided by the person (2026-11-29, after three rounds).** In every wireframe frame of `scenario-shapes` a fifth of a facing edge (at least 24 px long, clear of labels) passes when its brightest pixel is nearer the line's colour (Edge, or Orange for a highlighted edge) than Fill: `ShapesChecks.Present`, the one place, used by the primitives, turn, mirror and samples stages. It replaces Shed's within-10 `Line` rule there (unchanged elsewhere), T-213's 5-px axis skip, T-214's 45 degree rationale (its view is kept, harmless) and this task's skips. This supersedes "leave the box's axis-aligned edges unchecked": they are checked by presence. History: Shed's `Line` failed on `barrel-wireframe` edge 64-79 (peak 212, Edge 237) on 5 to 9 px stretches; a per-fifth skip under 5 px across removed nearly every fifth and failed its own guard (62 failures); an angle skip at 11.8 degrees left edge 64-79's 17.9 degree stretch at 212 failing.
- **Highlight colour, open (filter's answer, for the person to confirm or overturn; RV-112).** The presence rule leaves a plain Edge stretch able to pass as highlighted. The filter's rule: also test each checked stretch's brightest pixel by the midpoint between the line colours (nearer Orange than Edge for a highlighted one, the reverse for a plain one), no tuned number. It was built and run: every plain stretch passed (weakest edge pixel (182, 183, 183), squared gap 8,857 to Edge, 14,334 to Orange), and a `highlight` break (the barrel's ring 1 highlight drawn on ring 2, the wheel's dropped) failed 194 checks in `barrel-wireframe` and `wheel-wireframe`. It is not landed, because a real highlighted stretch fails it: `barrel-wireframe` edge 16-31, 0.7 to 0.9, brightest pixel (246, 218, 183), 9,401 from Orange and 3,358 from Edge (a vertex's white edge in the pixels round the stretch). The other orange stretches passed; the weakest passing one was well over the midpoint. No margin was added; the person decides between a margin, a narrower pixel window and leaving the rule at presence.
- **Barrel top and the sheet's vertical tiles, open (RV-112).** `CARVE_SHAPES_BREAK=mirror` now turns a vertical view's up vector too (`ShapesPlan.CameraOf`), so it applies to the top and bottom tiles. The barrel's top and bottom tiles still cannot fail on a turned camera: the perspective camera shows only the cap there (the ray row through the centre of the top view meets face 65 across the whole barrel), and the cap is the same turned half a turn. No quad of the bands has a sure probe from above or below, so no coloured face can show. Making them asymmetric needs a change to the mesh (a notch or a flat), so the saved samples would change: stopped, for the person. `ShapeSamplesTests` now works the samples' probes and pins this.
- **The one line rule is for edges.** The star arms of `TurnMirrorChecks.Stars` still use Shed's `Line` and `NotLine` on a 2.6-px arm: moved to presence and the hue rule, two of the turned block's arms failed (vertex 10's brightest pixel (242, 228, 213), vertex 11's (237, 237, 237), both the white edges at the vertex).
- **Measured peaks** (weakest brightest pixel that passed): primitives-wireframe edge 210; turn-rotated-wireframe edge 182; mirror-wireframe edge 212; barrel-wireframe edge 182, orange (227, 176, 89); wheel-wireframe edge 237, orange (255, 196, 89). Fill is 85, Edge 237, so the midpoint is about 161.
- **Breaks** (`CARVE_SHAPES_BREAK`, each run once): `hub` fails `wheel: mirror: vertices: expected 48, got 80` (331 checks); `asym` fails `vertex 48 is <0.3816, 0.25, 0>, expected <0.36, 0.25, 0>` (77); `edge` (new: every edge with an even low vertex predicted 0.1 m too high at its far end) is caught by the presence rule in `wheel-wireframe` and `barrel-wireframe`, "brightest pixel ... nearer Fill" (184). T-213's `mirror`, `segments`, `uv`, `colour` and T-214's `turn-sign`, `pivot`, `mirror-order`, `weld` all still fail as in their notes.
- **Frame review** (two subagents, Sonnet, every new frame of the wheel and barrel, judged by eye): shapes closed and symmetric, the hub boss on both sides, the bulge pair wider after on both sides (253 to 269 px, from `samples-silhouettes.txt`), the coloured face on the +X+Z side only and absent from -X and -Z, the sheets full. Reported and judged not defects: the checker look is the engine's per-cell hue checker (as in T-213's), the wireframe fill is the scenario's Fill (85, 87, 89), the sheet captions print float noise. No frame went to the person; nothing in them is a choice. Frames of the other stages are unchanged (only the checks changed).
- Not checked: the frames' exact pixel colours by eye (the scenario checks them), the samples' open in a running server beyond the scenario's reopen.
