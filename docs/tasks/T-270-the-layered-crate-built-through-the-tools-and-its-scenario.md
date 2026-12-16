---
description: >-
  samples/crate-layered.carve built through the tools: wood, painted planks chosen by select and dirt from occlusion as three layers, in suite scenario-layered with one layer edited and the others shown unchanged
---
# T-270 — The layered crate built through the tools and its scenario

**Status:** In Progress

**Pri:** P1

**Milestone:** M-30

**Batch:** — (standalone)

**Depends on:** T-267, T-269

**Verify:** server-unit, graphs-unit, graphs-regression, scenario-layered

## Goal

The layered crate, built through the tools from a plain launch, is shown whole and layer by layer. One layer is edited
and the others are shown unchanged, then it is saved, reopened and exported. Suite `scenario-layered` holds all of it.

## Scope

- **Build stage** (`BuildStage.cs`):
  - The crate as agreed, built with `define_mesh`, `extrude` and `set_uvs` or `unwrap`.
  - `crate-wood` from `define_material` with the planks base.
  - Two planks a side chosen by `select` and given to `define_layer paint` as `faces`.
  - `define_layer dirt` with the occlusion and grime mask.
  - Compared by content with `samples/crate-layered.carve` (T-265). A difference in the sample is fixed in Core's
    builder, which rewrites the sample, never by loosening the comparison.
- **Seen stage**:
  - the crate from front, back, three-quarter and top;
  - close on the bottom band at zoom 4;
  - a six-view sheet.

  Every pixel is worked from the geometry and the flattened texels: paint only on the selected planks, dirt darker
  within 4 cm of a band than at mid-plank (by the probe), and the lid free of dirt.
- **Edit stage**:
  - `define_layer paint` again with a new colour: every texel outside paint's mask is byte-equal to before, in every
    slot;
  - `move_layer dirt` under `paint`: the paint now covers the dirt where they meet;
  - `delete_layer` then `undo`: back byte for byte;
  - an `extrude` of a painted plank: its walls are painted (the mask follows, as agreed).
- **Saved stage**:
  - saved as `samples/crate-layered.carve` and reopened with its frames byte-identical;
  - exported, the `.glb` loaded through `IModelGeometryLoader.Load` with no warning and its textures byte-equal to
    the flatten;
  - `render_glb` against `render` under D-6's rule, with a control that must fail it.
- **Breaks** on the scenario side only (`CARVE_LAYERED_BREAK`): `paint-everywhere`, `dirt-inverted`,
  `edit-leaks` (the edit changes a texel outside the mask), `order-ignored`. Each must fail.
- A load-test project (`tests/Carve.LayeredLoad.Tests`) and `scripts/run-layered-scenario.ps1`, as the Weathered
  scenario has. Size the run under the 300 s guard, splitting by stage as `scenario-weathered` does if needed.
- **README**: the crate sample and how to reach it.

## Notes

- The person decided (M-30, T-269's frame review): add corner posts to the crate so the dirt layer reads; the dirt-alone frames were too thin without them. T-269's dirt views and luminance check must still pass after the change; re-check them.
- Read M-30's **Decided at planning (2026-12-01)** in `docs/milestones/M-30-layered-materials.md` first: every
  decision there binds this task. A rule it does not settle, or a check this task would loosen, goes back to the
  person rather than landing (CLAUDE.md, *Ask, don't land*).
- Re-measure every tool description this task touches against the 3,686 cut (`HelpToolTests`): `define_material`
  and `render` are within about 100 characters of it today, so new text goes to the tool's `Reference` (`help`).
- Content for the whole milestone, and the person's look at it. It draws many frames, so plan it as three agents:
  build and stages, the frame review (which opens every frame and the new goldens), and fixes. Every threshold it
  needs is ruled by the person before it lands, in one question.
- The crate layout is the filter's answer of 2026-12-01 (M-30's file), standing until the person confirms or
  overturns it. If the frames show the dirt too thin, corner posts go back to the person; they are not added here.
- The frame review looks at the dirt at the box's upright corners: T-266 measured the dirt mask there at 0.44
  within 1 cm of a band (open air on two sides), against above 0.5 elsewhere. If it reads too thin, corner posts go
  back to the person (Waystone's filter, 2026-12-15).
- `scenario-layered` is created by T-269; add it to this file's `**Verify:**` line once it is in `tests.json` here.

### Hand-off

Written by Claude Sonnet (claude-sonnet-5-5), first agent of three. Committed at 7182beb2, not finished: `cairn task T-270 verify`, the thresholds ruling, the person's look, `### As built`, README and `finish` are left.

**Done**
- Corner posts: 5 cm wide (cut 5 cm from each upright corner, so the outer planks are 10 cm and the middle two 15 cm), full height between the bands, 3 cm proud, extruded in one call with the bands (ids sorted). Core's `MaterialLayerTests.Crate()` builds them; `samples/crate-layered.carve` rewritten (`CARVE_WRITE_LAYERED_SAMPLE=1`). 5 cm is the planning sketch's scale (bands 8 cm tall, 3 cm proud, planks 15 cm).
- T-266's `LayerMaskBakeTests` re-aimed, not loosened: the band check counts plank texels only (`Along < 0.25`, replacing `NearAnUprightCorner`), the mid-plank zero check only 10 cm or more from a post wall (`Along < 0.15`). Regression tests pass unchanged. T-269's checks pass unchanged with the posts (dirt close share 0.137 vs the 0.1 line, on-minus-off luma -0.243).
- Scenario stages in `scenarios/Carve.Scenario.Layered`: Build (primitive, loop_cut, select, extrude, unwrap, define_material, define_layer x2, saved and held to the sample text), Seen (front, back, three-quarter, top, bottom-band close, six-view sheet, plus dirt-off frames), Saved (save/open frames byte-identical, export, render_glb vs render with control), Edit (repaint, move_layer, delete_layer + undo, extrude of a painted plank + undo), then T-269's LayerViewsStage. Breaks (`CARVE_LAYERED_BREAK`): `paint-everywhere`, `dirt-inverted`, `edit-leaks`, `order-ignored` added to the existing three.
- `tests/Carve.LayeredLoad.Tests` (4 tests: saved = sample by content, glb loads clean with textures byte-equal to the flatten, repaint changes no texel outside paint's mask in any slot, move/lid/near-band texel checks), `scripts/run-layered-scenario.ps1`, `Carve.slnx`, tests.json (scenario-layered now runs the script; est 180 s).
- `scripts/run-layered-scenario.ps1` passed end to end (scenario about 80 s + checks about 78 s, under the 300 s guard).

**Left**
1. The thresholds, one question to the person (with the frame review): green gap 0.05 (T-269's, ruled); dirt gap 0.02 (recommend; 0.03 failed the back view at 0.026, front 0.130, three-quarter 0.137); repaint red gap 0.1 (measured 0.545); cover gap 0.03 (measured 0.065); lid mask at most 0.01 (measured 0). Load test texel thresholds: mean darkening by a band above 0.02. `Thresholds` in `SeenStage.cs` marks them proposed.
2. One deviation to confirm: the spec's "dirt darker within 4 cm of a band than at mid-plank" is measured as the gap with the dirt minus the same gap with the dirt deleted then undone, because the back's wood is brighter by the top band than at mid-plank with no dirt (0.41 vs 0.34), so the plain gap was 0.006 there. The plain gap is still logged.
3. Frame review findings to fix before the person sees anything (round-1 folder in G:\My Drive\artifacts\carve\M-30\T-270\round-1, run 6 of artifacts/scenarios/layered):
   - Frames show broad dark slanted streaks across the planks that stay when the dirt is deleted (`edit-dirt-deleted`): not the dirt layer; probably the wood base graph or the post/band UV unwrap, or the lighting. Trace it first. (Not checked by me against run 1 before the posts.)
   - Dirt barely separates from the streaks in the shaded frames; the subagent suggests lower raking light or a darker framing. The back dirt-alone frame is faint. The close dirt frame and front dirt-alone read clearly.
   - `edit-dirt-under-paint` does not visibly differ from `edit-repainted` (measured luma +0.065 near bands); a tight crop or before/after pair is needed for the person.
   - `seen-close-bottom-band`: the lower half is empty; centre the corner and zoom.
   - Sheet tiles flat in tone.
4. Breaks: the four new breaks were started in the background (artifacts/scenarios/layered/7 to 10, in the order paint-everywhere, dirt-inverted, edit-leaks, order-ignored); read each `failures.txt`: every one must fail. Not read before this hand-off.
5. `cairn task T-270 verify` has not run; add `scenario-layered`, `graphs-unit`, `graphs-regression` (and `server-unit`) to this file's `**Verify:**` line. README crate sample paragraph. Re-measure no tool description (none touched). `### As built`, `cairn lint`, `finish`.
6. The person's look: the six-view sheet, the bottom-band close with the posts' dirt, the paint-edit before/after, the move_layer result, plus the thresholds question, via `mcp__waystone__review`. Not asked yet.
