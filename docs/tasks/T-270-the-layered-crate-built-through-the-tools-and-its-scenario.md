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

### Hand-off

Sonnet, third session. Done and committed (code), not yet captured or reviewed by the person:

- **The person's decision 1 (stale test):** `LayerFlattenRegressionTests` `midPlank` now also needs the point over 10 cm from a corner post (`Along < 0.17`); dirt beside a post is the crevice the posts were added for. Passes at 256 and 1024.
- **The person's decision 2 (grooves line up across the edges):** `unwrap`'s islands each drew their own plank pattern. The faces of the crate's outer shell (a plane 29 cm or more from the centre) now get metre-true, grain-upright UVs by `CrateUvs` through `set_uvs`: planar by the face's normal, 0.4735 UV per metre, each of the six groups at an offset chosen so the grooves (every 1/8 of u) continue round the four upright corners (10 grooves round the 2.64 m ring, so the phases close) and across the lid's front and back edges. The 3 cm step walls (band undersides and tops, post walls) are `unwrap`ped into the right-hand strip `[0.875, 0, 1, 1]`, margin 0.0078125 (both exact in binary, so Core and the tool agree). The streak fix stays: no stretched islands, every sharp edge is still a seam. Same code in `BuildStage.cs` and Core's `MaterialLayerTests.Crate()`; `samples/crate-layered.carve` rewritten (`CARVE_WRITE_LAYERED_SAMPLE=1`), the scenario's build equals it.
- **Group seating:** the first seating (2 x 2, lid below) put the front where the grime breakup (3 x 3 cells over the atlas) is nearly 0, so the front's dirt gap read 0.010 against 0.02. The groups were seated by a grime map: front and back on the left where the grime is high, the sides on the right, the lid at the top left (grime low, so the lid stays clean) and the underside bottom right. Phases are unchanged by it (offsets differ by whole grooves).
- **Checks after it:** run 19, 0 checks failed, 4 load checks passed (front gap 0.128, back 0.098, three-quarter 0.147, move_layer 0.075 against 0.02/0.03; every other threshold unchanged and not loosened). Core `MaterialLayerTests` pass; `Carve.Graphs.Tests` layer, mask and bake tests pass. One re-aim: `LayerMaskBakeTests` `An_inverted_occlusion_term_is_0_on_the_lid...` baked at 256, where metre-true UVs leave 480 texels within 1 cm of a band against its floor of 500; it now bakes at 512 (all its assertions unchanged).
- **Left:** (1) `git rebase origin/milestone/M-30`; (2) `cairn task T-270 verify` until clean; (3) one re-capture, then a subagent review of the changed frames asking "do the grooves now line up across the crate's edges?" (frames are in `artifacts/scenarios/layered/19/frames`, the sheet `layered-seen-sheet.png`, the front three-quarter `layered-seen-three-quarter.png`; the last viewed frame, the front, shows two broad dark grooves at x of plus and minus 0.13 m that cross the bands and posts: they are 3 cm wide because the planks graph pitch is 1/8 u, i.e. 26 cm at this scale, not the 15 cm of the geometric planks); (4) the review to the person through `mcp__waystone__review` under `G:\My Drive\artifacts\carve\M-30\T-270\round-3` (sheet and front three-quarter, saying the grooves were changed at their request), record the answer and whose it is; (5) fold this section and the decisions into As built, commit, `cairn lint`, `cairn task T-270 finish`.
- **Surprising:** the grime breakup is placed by atlas position, so any re-layout moves where the dirt shows; seat groups by the grime map, not by tidiness. Opened 4 images so far (front, front dirt-alone, uvs dirt mask of run 18, none of run 19).
- **Session 4 (Sonnet):** rebase was a no-op (already up to date with origin/milestone/M-30). Frame review of run 19 done by a Sonnet subagent (10 frames opened, rest by hash): grooves line up across the upright corners and lid edges; the 26 cm grooves against 15 cm planks show as two wide dark stripes per face, no clash or moire (taste only: stripes heavy); dirt reads at the base and beside posts/bands, lid cleaner; no real defects. seen-front-glb and seen-three-quarter-glb differ by hash from their originals (unchecked; the scenario checks passed). **Blocked:** the person review could not be sent: drive G: does not exist on this machine now, so the round-3 files could not be staged (a first attempt returned "images not found"). Left: stage `layered-seen-sheet.png`, `layered-seen-three-quarter.png`, `layered-seen-front.png` under `G:\My Drive\artifacts\carve\M-30\T-270\round-3` once G: is back, send the review, then steps 4 of the task (verify, As built incl. the filter 512-bake answer with measured counts at 256 and 512, commit, lint, finish).
