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

### Hand-off

Run on Claude Sonnet 5.5 (`claude-sonnet-5-5`), first agent, stopped at the 60-call checkpoint.

**Done.** `BevelStage.cs` (after `TessellateStage` in `CutsStages.cs`), `CutsChecks.Break` (`CARVE_CUTS_BREAK`), the sample copied beside the scenario in the csproj. Committed (`a13aa78f`); `cairn task T-257 verify` is `VERIFY PASS` (core-unit, server-unit, scenario-cuts). Frames: `bevel-before`, `bevel-front-right` (direction 0.8, 0.5, 1), `bevel-back-right` (0.75, 0.2, -1, chosen so the corner triangle is hidden), `bevel-top`, `bevel-left` (-1, 0.5, 0.5), `bevel-wire` (the five new faces highlighted), `bevel-smooth`, `bevel-undone` (byte-equal to before, asserted). Each break switch fails alone: `bevel-mirror` 461 checks, `bevel-soft` 1 (the hard-edge list).

**Left.** (1) The frame review by a `sonnet` subagent over the new frames (`cairn test artifacts scenario-cuts`, nothing else rerun); existing Cuts frames to be compared by hash (not done). (2) `### As built` (below facts). (3) `cairn lint`, rebase on `origin/milestone/M-39`, verify again, `finish`.

**For As built.**
- Colours: every face is predicted by `ColourRule.Lit` at `Exact` (2). Face 2 at the first back-right direction (0.45, 0.4, -1) and faces 0 and 4 at the first left direction missed by 3 to 5, so both directions were moved to less grazing ones; no tolerance was loosened.
- Chamfers and the corner triangle are uncoloured (grey): each joins two differently coloured faces.
- Wireframe: all 13 new edges in sight are drawn in the edge colour, the closest pixel 0 off it (standard 10 limit), measured on these slopes.
- `check`: the block needs UVs for the chamfers to be unmapped, so the check runs on a second build (`project_uvs` box, then the bevel again, after the saved-sample compare and the undo frame). The one warning is "5 faces have no UVs ... faces[6], faces[7], faces[8]"; `get_mesh` `uvs` names faces 0 to 5.
- bevel-top: the vertical chamfer 6 is edge-on from above; it shows only as the footprint's cut corner.
- **Smooth, the hard rims do not crease (decided).** `set_shading` reports the hard edges `[9,10]` and `[15,16]` (the rims), but in the render the light across them matches (off by at most 0.059, in the middle 0.006 to 0.03 against 0.17 flat), as at the soft rims. Cause: D-6's per-corner fans split only at two hard edges, and each rim end has one. The person approved (Waystone review, round 1, plain "Approved", not the filter) asserting what the engine does: the check is "no rim creases", limit 0.1, and the hard rims are held by the hard-edge list. Engine need for M-14: a hard rim that ends at a vertex with one hard edge does not crease. Not filed as a request.
- The stage leaves one mesh (`delete_mesh pyramid` at its end), since later stages call tools without `mesh`.
