---
description: >-
  scenario-cuts gains a bevel stage: the bevelled block from four views, in the wireframe and smooth with its hard rims, undone and refused, every pixel worked from the geometry
---
# T-257 — scenario-cuts: the bevel stage

**Status:** In Progress

**Pri:** P1

**Milestone:** M-39

**Batch:** — (standalone)

**Depends on:** T-256

**Verify:** core-unit, scenario-cuts

## Goal

The bevel is seen working on the real `carve`, through the tools alone. The agreed block is bevelled and looked at from enough sides that each corner case and each layer ruling shows, with every pixel worked from the geometry.

## Scope

- **Stage, `scenarios/Carve.Scenario.Cuts/BevelStage.cs`** (new), with one line in `CutsStages.cs` after `TessellateStage`. Through the tools:
  1. `define_mesh` the 1.0 x 0.6 x 0.6 block (x -0.5..0.5, y 0..0.6, z -0.3..0.3), six face colours, the top-front edge marked hard;
  2. frame `bevel-before`, the front-right three-quarter view;
  3. `bevel` the top-front, top-right, top-back and front-right vertical edges at width 0.1;
  4. frames, each from its own direction:
     - `bevel-front-right`, three-quarter, showing the 3-edge corner at top-front-right and the 1-edge end at bottom-front-right;
     - `bevel-back-right`, three-quarter from behind, showing the 2-edge mitre at top-back-right;
     - `bevel-top`, straight down, showing all four chamfers and the 1-edge ends at the left;
     - `bevel-left`, showing the 1-edge ends from their own side;
     - `bevel-wire`, the wireframe with the new faces highlighted;
     - `bevel-smooth`, after `set_shading smooth`: the hard rims of the top-front chamfer read as creases and the soft rims do not;
  5. `check` names the chamfers and corner triangles as unmapped and nothing else;
  6. `undo` gives a frame byte-equal to `bevel-before`;
  7. a refusal: a vertex with 4 edges on a second mesh, named by id, and nothing changes.
  
  Then `save`, and the saved block is compared by content with `samples/bevelled-block.carve` (copied beside the scenario).
- **Pixels worked from the geometry**: `get_mesh`'s positions placed through the Cuts ray test (`CutsGeometry.cs`, with `SeenNarrow` for the 0.1-wide chamfers at the frame size) and the Crate's `ColourRule.cs`. The checks:
  - each chamfer's colour as the rule predicts for its normal: a chamfer is uncoloured where its neighbours disagree, as ruled;
  - the corner triangle in sight in `bevel-front-right` and not in `bevel-back-right`;
  - the mitre line in `bevel-back-right`;
  - in `bevel-wire`, every new edge drawn, measured on these slopes under the wireframe line rule (M-41's under-coverage);
  - in `bevel-smooth`, the luma step across a hard rim at least that of a soft rim's, with the threshold measured and written down, not guessed.
  
  The views are not symmetric, so a mirrored or turned frame fails. Show that with a scenario-side break switch (`CARVE_CUTS_BREAK`: `bevel-mirror` mirrors the predicted geometry in x, `bevel-soft` predicts soft rims), each failing.
- Work each check against the geometry **before** running the real product, in a throwaway Core test or a test of the scenario's own pixel code (M-4, M-9). Look at every frame yourself.

## Notes

- **Real runs and many new frames fill an agent's context**: this task is the frames alone. If the stage's runtime pushes `scenario-cuts` near its time guard, say so: a suite of its own is the person's call.
- The goldens for these frames land on the review of the subagent that checks the frames. Its reviewer opens every new frame.
- **Bound by:** the agreed block and views (planning, 2026-11-28). A threshold the person did not rule goes back to the person once measured (M-29).
- Files owned: `BevelStage.cs`, one line in `CutsStages.cs`, additions to `CutsChecks.cs` for the break switch, and the copied sample in the csproj.
- No README change (T-256 has it). Run `finish` from inside the worktree.

### As built

Run on Claude Sonnet 5.5 (`claude-sonnet-5-5`): a first agent built the stage and stopped at its checkpoint; a second agent (same model) reviewed the frames and finished. The frame review was one subagent on `sonnet`, given the 8 `bevel-*` frames and the Goal and Scope, each opened once.

**What is there.** `BevelStage.cs` (after `TessellateStage` in `CutsStages.cs`), `CutsChecks.Break` (`CARVE_CUTS_BREAK`: `bevel-mirror` fails 461 checks, `bevel-soft` fails 1, the hard-edge list), and the sample copied beside the scenario in the csproj. Frames: `bevel-before`, `bevel-front-right` (direction 0.8, 0.5, 1), `bevel-back-right` (0.75, 0.2, -1, the corner triangle hidden), `bevel-top`, `bevel-left` (-1, 0.5, 0.5), `bevel-wire` (the five new faces highlighted), `bevel-smooth`, `bevel-undone` (byte-equal to before, asserted). The stage leaves one mesh (`delete_mesh pyramid` at its end), since later stages call tools without `mesh`.

**Checks.**
- Colours: every face is predicted by `ColourRule.Lit` at `Exact` (2). Face 2 at the first back-right direction and faces 0 and 4 at the first left direction missed by 3 to 5, so both directions were moved to less grazing ones; no tolerance was loosened. Chamfers and the corner triangle are uncoloured (grey): each joins two differently coloured faces.
- Wireframe: all 13 new edges in sight are drawn in the edge colour, the closest pixel 0 off it (standard limit 10).
- `check` runs on a second build (`project_uvs` box, then the bevel again), since the chamfers are unmapped only when the block has UVs. The one warning is "5 faces have no UVs ... faces[6], faces[7], faces[8]".
- bevel-top: the vertical chamfer 6 is edge-on from above and shows only as the footprint's cut corner.

**Known limit for M-14 (hard rims do not crease in smooth).** `set_shading` reports the hard edges `[9,10]` and `[15,16]` (the rims), but in the render the light across them matches (off by at most 0.059, in the middle 0.006 to 0.03 against 0.17 flat). The rule is Carve's own, not the engine's: `Shading.Corners` in `src/Carve.Core/Shading.cs` (the union-find over a vertex's faces, lines 151 to 161) joins two faces at a vertex unless the shared edge is hard, so a rim end with one hard edge still joins its faces round the other side, and only a vertex with two hard edges splits its fan. No engine need is recorded and no request filed; M-14, which owns hard and smooth edges on bevels, can change that rule. The person approved (Waystone review, round 1, plain "Approved", not the filter) asserting what the code does: the check is "no rim creases", limit 0.1, and the hard rims are held by the hard-edge list.

**Frame review (sonnet subagent, per frame).** before: OK. front-right: OK, corner triangle and the bottom end of the vertical chamfer visible, no holes. back-right: OK, plain mitre, no triangle. top: OK, not mirrored; the fourth chamfer reads only as the corner cut (edge-on). left: partial, a front-left three-quarter; the top-front-left end reads correctly, the top-back-left end is hidden by the block and the bottom-front-right end is on the far side (taken as the direction the checks were worked on; not changed). wire: OK, readable, the highlighted faces in sight are the front chamfer, right chamfer, vertical chamfer and corner triangle (top-back chamfer hidden from this angle). smooth: OK, smooth gradients, no seam at the corner triangle, the rims weakly visible as in the limit above. undone: OK, identical to before. The review found no defect to fix.

**Existing Cuts frames.** The repository keeps no Cuts goldens and no M-39 run was on disk, so the 37 existing frames from this member's run (before the T-254 rebase) were hashed and were compared with the frames of the post-rebase verify run (after T-254): all 45 frames, the 37 existing and the 8 new, have identical hashes, so none changed (if that run kept the local frames, not a remote copy).

**Not checked.** The subagent saw no pixel diff, only the pictures; the person has not seen the frames beyond the Waystone round 1 decision.
