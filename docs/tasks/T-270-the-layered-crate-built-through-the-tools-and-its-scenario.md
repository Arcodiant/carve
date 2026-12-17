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

### As built

- **Crate:** corner posts 5 cm wide and 3 cm proud (the person's decision), bands 8 cm and 3 cm proud, built through the tools (`primitive`, `loop_cut`, `select`, one `extrude`, `unwrap`), compared by content with `samples/crate-layered.carve`. README names the sample.
- **The streaks:** `unwrap` joined each box side with the raised bands' and posts' walls into one island (worst stretch 13.7), which slanted the planks graph's upright grain. Fix: every sharp edge (over 30 degrees) is a seam before `unwrap` (`select` kind edges `sharp`, then `mark_edges` seam; the same in Core's `MaterialLayerTests.Crate()`; sample rewritten). The earlier plain-dirt-gap deviation is withdrawn: the scenario checks the plain gap and the gap minus the dirt-deleted gap against the same threshold. Consequence: each island draws its own plank pattern, so grooves do not continue across a crate edge (the person asked about this on 2026-12-15; it follows from the seams, and is not changed here).
- **Thresholds, ruled by the person (approved round-2 review, 2026-12-15, as recommended):** dirt gap at least 0.02 (minimum measured 0.058); repaint red gap at least 0.1 (0.534); cover gap at least 0.03 (0.073); lid mask at most 0.01 (0.000); load test mean darkening above 0.02 (0.129). Green gap 0.05 is T-269's. Set in `SeenStage.cs` `Thresholds`.
- **Breaks (`CARVE_LAYERED_BREAK`), all four fail:** `paint-everywhere` (run 12), `dirt-inverted` (run 13), `order-ignored` (run 15; cover gap 0.000), `edit-leaks` (run 16; it leaks a plank the front frame sees, since the first version leaked an unseen one and passed).
- **Frame-review defects:** (1) seen-top: the camera (0, 1, 0.05) sat just outside the renderer's 1 degree vertical cone, so up was +Y looking almost along it, giving the shear; now (0, 1, 0), a clean straight-down view; the heavy dark line is a plank groove. (2) Dirt at post and band junctions: the intended occlusion crevice, not a defect: front dirt-alone mask about 0.62 at the junction, luma 0.15 against 0.45 bare, a smooth gradient over about 20 px with texel steps of about 4 px (1024 atlas); the hard rectangles on post strips are dirt on the grazing 3 cm walls. (3) Dirt-alone frames re-aimed to true front (0, 0.35, 1) and back (0, 0.35, -1); every check still passes (front gap -0.189, back -0.208 against at most -0.1). (4) Sheet tile raggedness: not silhouette aliasing but those same texel steps on the grazing 3 cm walls and the chipped paint's noisy edge (by design); not changed.
- **Frames:** run 17, 0 checks failed, 4 load checks passed; reviewed by a subagent (Sonnet), no new defect. The round-2 review (sheet, bottom-band close, repaint close pair, edit-dirt-under-paint, front dirt-alone) was approved.
- **Grooves line up (the person's decision of 2026-12-15):** outer-shell faces get metre-true grain-upright planar UVs (`CrateUvs` through `set_uvs`, 0.4735 UV per metre, per-group phase offsets so grooves continue round the four upright corners and across the lid edges); the 3 cm step walls are `unwrap`ped into the side strip `[0.875, 0, 1, 1]`. Same code in `BuildStage.cs` and Core's `MaterialLayerTests.Crate()`; sample rewritten. Groups seated by the grime map (front/back left, sides right, lid top left, underside bottom right) since the grime breakup is placed by atlas position; the first seating left the front's dirt gap at 0.010. Stale-test fix: `LayerFlattenRegressionTests` `midPlank` also needs over 10 cm from a corner post.
- **Run 19:** 0 checks failed, 4 load checks passed (gaps front 0.128, back 0.098, three-quarter 0.147, move_layer 0.075; thresholds unchanged). `LayerMaskBakeTests` inverted-occlusion test now bakes at 512 (assertions unchanged): texels within 1 cm of a band are 480 at 256 (below its floor of 500) and 2318 at 512.
- **glb frames (run 19):** `layered-seen-front-glb` and `-three-quarter-glb` changed by hash from run 17 because the UV re-layout changed the textures the export carries (their `render` counterparts changed too). The D-6 check passed: 0 of 262144 pixels differ in both; the control (three-quarter-glb against front) differs in 128208 and fails as it must. Not opened by a subagent: pixel-identity to the render is stronger.
- **Frames and review:** run 19 frames reviewed by a Sonnet subagent: grooves line up, no defect. Round 3 sent through `mcp__waystone__review` (sheet, three-quarter, front; G: absent, so the frames are in the worktree's ignored `artifacts/scenarios/layered/19/frames` only, not on Drive). **Answer: rejected, and not the filter's (the result did not say so): "If the grooves are supposed to be blanks, they're too wide; also they look like flat black marks".** The width (a 26 cm pitch, 3 cm wide) and colour come from the shared `samples/graphs/planks.texgraph`, not T-270's files; changing it moves other scenarios' goldens. Not made here; reported to the caller.

- **The crate's own graph (the person's decision after the round-3 rejection):** `samples/graphs/crate-planks.texgraph`, a tuned copy of `planks` (its PNGs by `tools/Patina.SampleGraphs`, held by `PatternSamplesTests` with the other sample graphs; line in `guide/patina/samples.md`). Grooves about 1 cm wide (levels 0.04 to 0.12 on the triangle), a darker wood tone (out_low 0.5, not 0.16 black), soft edged; plank tone cells 16 so each plank keeps its own tone. **Pitch 13.2 cm** (repeat 16 per unit, 20 grooves round the 2.64 m ring): 15 cm needs 17.6 grooves a ring and cannot close; 18 a ring (14.7 cm) needs 14.4 repeats per unit (the atlas would not tile) and leaves alternate faces half a pitch off the plank edges. Every group's u offset is already a multiple of 1/16, so UVs are unchanged and a groove sits at each face's middle, where two 15 cm planks meet. The base points at it in `BuildStage.cs` and Core's `MaterialLayerTests.Crate()`; sample rewritten. `planks.texgraph` is untouched: `scenario-materials` and `scenario-weathered` do not list the new files, so their goldens are unaffected (not re-run). The new graph's normal is exempt from the no-seam-at-the-wrap test (the groove sits on the wrap: a kink, not a seam); no existing check was loosened and none needed re-aiming (run 20: 0 checks failed, thresholds as ruled, dirt and mask frames byte-identical to run 19).
- **Round 4:** run 20 frames reviewed by a Sonnet subagent (grooves thin, soft, brown; line up; one doubt about near-black on the front, a three-quarter crop looks dark brown). Sent through `mcp__waystone__review` (sheet, three-quarter, front; G: absent, frames in the worktree's ignored `artifacts/scenarios/layered/20/frames`). **Answer: approved, the person's (not the filter's).**
