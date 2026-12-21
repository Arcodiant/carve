---
description: >-
  scenario-cuts conforms a trim strip to M-45's CRT glass along -z at a 0.2 mm gap, checks the gap at every conformed vertex after save and reopen, and shows it in six frames worked from the geometry
---
# T-384 — The trim strip conformed to the CRT glass in the Cuts scenario

**Status:** Open

**Pri:** P1

**Milestone:** M-50

**Batch:** — (standalone)

**Depends on:** T-383

**Verify:** scenario-cuts

## Goal

On the real `carve`, a trim strip is laid on the convex CRT glass at a 0.2 mm gap through `conform`. The gap holds
at every conformed vertex after save and reopen. The result is seen in six frames, each pixel worked from the
geometry: before, after, the gap, the wireframe, the checker and reopened.

## Scope

- **`ConformStage.cs`** in `scenarios/Carve.Scenario.Cuts/`, with one line in `CutsStages.cs` after M-45's stages.
- **`ConformScene.cs`**, the helpers T-385 reuses:
  - opening the glass;
  - building a strip by `define_mesh` from its sizes and segment count;
  - the exact distance from a point to the glass's placed triangles, worked in the scenario from `get_mesh`, never
    from the product's `Conform` or `measure`;
  - the gap checks.
- **The build, through the tools, as T-383's `### As built` records:**
  1. `open` `samples/crt-face.carve`, copied beside the scenario as M-45's stages do.
  2. `define_mesh` `trim`.
  3. `set_colour`.
  4. `project_uvs box`.
  5. Frame 0.
  6. `conform` bottom at offset 0.0002 along [0, 0, −1], max 0.05.
  7. `conform` top at offset 0.0032.
  8. Save into the run folder and compare by content with `samples/crt-trim.carve`, copied beside the scenario.
- **Checks by numbers** (the milestone's content check):
  - every conformed vertex's distance to the glass is its offset within 1e-6 m (0.0002 bottom, 0.0032 top);
  - x and y are unchanged;
  - the glass's vertices are equal to before, bit for bit, from `get_mesh`;
  - the answer's `gap` and `sag` agree with the scenario's own numbers;
  - all of it again after `save`, `open` of the saved file and `get_mesh`.
- **Frames.** Each is held to pixels worked from the geometry by the cuts' ray test (`CutsGeometry.cs`). Each
  shaded frame is held to the 25-luma contrast floor. Every view carries a check a mirrored or flipped camera would
  fail: the strip's dark-orange −y side, and the glass's orange +x side.
  0. `conform-trim-before`: three-quarter, shaded. The strip flat above the glass. Silhouette probes show the gap
     between them is wider at the strip's ends than at its middle.
  1. `conform-trim-after`: the same view. The strip on the glass, following its curve.
  2. `conform-trim-gap`: grazing along the strip, at zoom 8 on its +x end, size 1024. The 0.2 mm gap is about 4–5 px
     there.
     - **A planning check found that exactly level from −y, the dome's ridge at y = 0 stands about 0.4 mm above the
       strip's lower edge, 60 mm nearer the camera, and hides the gap.** Raise the camera at least 2° above level,
       or look from +y.
     - Choose the view by the ray test, so that pixels between the strip's lower edge and the glass are worked as
       not-strip.
     - The check: along a column through the strip's end, the run of not-strip pixels between the strip and the
       glass is predicted and found.
     - If no view gives the gap at least 3 px, stop and ask the person. Do not make the gap bigger.
  3. `conform-trim-wireframe`: zoomed on the strip, its edges following the curve. Probes go on the strip's own
     edges where the ray test has them in sight. The glass's lattice edges keep M-41's 3/4-coverage allowance, as
     M-45's stages use it. An edge hidden under the strip is not demanded: the shared wireframe rule counts every
     edge of a front-facing face as visible, and that rule bent two M-43 stages. If it cannot hold here, stop and
     ask; do not loosen it.
  4. `conform-trim-checker`: the checker look on the strip, its cells as frame 0's UVs give them (UVs kept). Worked
     from `get_mesh`'s UVs by the shared checker sampling the Shapes and Uvs scenarios use.
  5. `conform-trim-reopened`: frame 1's view after save and reopen, byte-identical to frame 1.
- **Breaks.** Add rows to `CARVE_CUTS_BREAK`, on the scenario side only. Each must fail the stage. Give the table
  under `### As built`:
  - `conform-offset-sign`: the prediction takes −offset;
  - `conform-face-normal`: the prediction offsets along the face normal, not the interpolated one. Say whether this
    one can fail at 1e-6 on this glass; the planning probe says the two differ by under 1 nm. If it cannot, replace
    it with a break that can and say so;
  - `conform-mirror`: the strip predicted at y = −0.06;
  - `conform-uv`: the checker predicted from conformed positions, not the kept UVs.
- **Time.** Measure the stage's time. M-45 also adds stages to scenario-cuts. If the suite then runs past half its
  guard, say so under `### As built`: splitting the suite is the person's call.

## Notes

- **Ruled by the person at planning (2026-12-20):** the scene and the frames as sketched in M-50. The gap frame's
  camera height is the one change from the sketch, from the planning check above.
- **Plan the frame review as a second agent** (the M-6, M-7 and M-21 lesson). After the stage passes, a fresh agent
  opens every frame itself and reports what it sees, before the task is called done.
- Put a first frame in front of the person early, frames 1 and 2 at least, before thresholds are built around them
  (the M-30 lesson).
- **A tolerance looser than above, a probe moved off the planned feature, or a wireframe rule bent goes back to the
  person.**
- This is concrete work: use Sonnet.
- **Shared files.**
  - This task owns `ConformScene.cs` and adds one line to `CutsStages.cs`. T-385 runs after it.
  - If an M-45 stage is still landing, that conflict only adds: keep both sides.
- **Write under `### As built`, for T-385:**
  - the helpers' names;
  - the gap frame's view;
  - the stage's time.
