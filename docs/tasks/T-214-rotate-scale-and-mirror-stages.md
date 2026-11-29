---
description: >-
  scenario-shapes gains a stage for rotate and scale on an L-block about a tilted axis and one for mirror with its new faces highlighted, every pixel worked from the geometry
---
# T-214 — Rotate, scale and mirror stages

**Status:** In Progress

**Pri:** P1

**Milestone:** M-10

**Batch:** — (standalone)

**Depends on:** T-210, T-211, T-213

**Verify:** core-unit, server-unit, scenario-shapes

## Goal

`rotate`, `scale` and `mirror` seen on the product: an asymmetric block turned about a tilted axis and scaled about a
corner, and a half mirrored into a whole, each from more than one side, each pixel worked from the geometry.

## Scope

- **`TurnStage.cs`** (one line added to `ShapesStages.cs`):
  - The L-block is a `primitive box`, with one end face extruded and one face coloured, so nothing in it is
    symmetric.
  - Steps: `rotate` its arm about `[1, 1, 0]` by 30° about a pivot at the elbow, then `scale` the whole block by
    `[1, 0.5, 2]` about a corner, then `undo` twice. The undone frame is byte-equal to the first frame.
  - Frames are taken before, after each step, from the front and the back-right three-quarter, and in the wireframe
    with the moved vertices highlighted.
  - Refusals are called and their text checked: a zero axis, a factor ≤ 0 naming mirror, and a fold.
- **`MirrorStage.cs`**:
  - The subject is half of an asymmetric shape: a box primitive at x 0..1, with its x = 0 face deleted, a face
    extruded on the +z side and one face coloured. It is mirrored with `axis x`.
  - Frames are taken before and after, from the front, top and three-quarter. The wireframe has the created faces
    highlighted and the welded seam on show, labelled.
  - The checks: `check` closed, with the flipped-UV warning present as T-211 said, then gone after `unwrap`. The
    refusals are also called: a face in the plane, and a weighted mesh.
- **Every frame has a positive pixel check and guard points** a mirrored camera fails. Use T-213's shared rules and
  linked files only; a rule T-213 did not name goes back to the person.
- **Breaks on the scenario side:** `CARVE_SHAPES_BREAK` gains `turn-sign` (predicted at −30°), `pivot` (predicted
  about the origin), `mirror-order` (the created ids predicted in descending order) and `weld` (predicted unwelded).
  Each fails at its own check, and the table is reported.
- Work the probe points first in `ShapesGeometry` (T-213's Core test).
- `README.md`: nothing expected. Say so in `### As built`.

## Notes

- Add `scenario-shapes` (created by T-213) to this file's `**Verify:**` line in the first commit, once T-213 has landed: lint refuses a suite that does not exist yet.

- Look work: plan a separate frame-review agent. Keep the stages within the suite's time guard, and split the suite if
  the two stages push it past 300 s (ask first).
- Do not touch `PrimitivesStage.cs` or T-213's baselines. Ask before re-taking any frame.
- Not design-heavy: it checks what T-210 and T-211 decided.

### Hand-off

*Model: Sonnet (claude-sonnet-5-5). Stopped at the checkpoint (about 47 calls, code committed, scenario run with failures, no capture review yet). Two questions for the person block the turn stage.*

- **Done:** `TurnMirrorPlan.cs` (pure plan, linked into the Core test project and `tests.json` core-unit inputs), `TurnMirrorChecks.cs`, `TurnStage.cs`, `MirrorStage.cs`, two lines in `ShapesStages.cs`, `scenario-shapes` on `Verify:`, and `tests/Carve.Core.Tests/TurnMirrorGeometry.cs` (4 tests, passing: turned and scaled positions, refusals, mirror ids against `MeshMirror`, every probe's ray test sure). The stages start with `clear` (so the frames hold only their own mesh) and `MirrorStage` ends with `clear`. The four new `CARVE_SHAPES_BREAK` values (`turn-sign`, `pivot`, `mirror-order`, `weld`) are in the plan; not yet run, the table is not written.
- **Mirror stage: run clean** (no failure from `mirror-*` frames or checks) after the vertex-label zones were left out of the wireframe probes and edge stretches (within 24 px of a vertex label, as T-213 does for the cylinder's labels). The flipped-UV warning text is "N faces have flipped UVs", and it is gone after `unwrap`.
- **Turn stage: fails, 2 causes, both rules T-213 did not name (questions for the person):**
  1. **Non-planar faces.** Turning only the arm's end face (the only reading of "rotate its arm") twists the four arm side quads out of plane (T-210's non-planar warning). The shared ray test (`Solid.Seen`) models a face as a flat polygon, but the render draws two triangles from ear-clipping, so about 30 probes near those faces read a face's colour where the ray test says "nothing" (`turn-rotated-front`, `-back-right`, `-wireframe`, and `turn-scaled-front`). Options: (a) skip probes on a non-planar face (a coverage loosening), (b) model each such quad as the two triangles the render uses (needs the diagonal rule of `Triangulator`'s ear clip, which the scenario cannot link), (c) rotate a different set (changes the spec). Not decided.
  2. **Wireframe line at exactly 45 degrees.** T-213's `Line` rule excludes edges within 5 px of axis-aligned; a 45 degree edge also keeps one sub-pixel offset along its length and peaks at 210 (Edge is 237): `turn-rotated-wireframe` edge 3-7 (two stretches, 27 below Edge). Options: also exclude edges within 5 px of 45 degrees (same reasoning as T-213's answer 1), or pick another wireframe direction. Not decided.
- **Also left:** `turn-rotated-wireframe` reports "no highlighted vertex is in sight": `Stars` tests visibility with `FirstHit` at the vertex itself, which is ambiguous exactly on a corner; use a point nudged toward the eye. The star arm is 2% of the bounds radius (CrateLooks' rule) and its Orange line check is unproven. Then: run `cairn task T-214 verify` clean, the breaks (run each with `CARVE_SHAPES_BREAK=...`, record which check fails), a frame review by a subagent of all 16 frames (`turn-*` 9, `mirror-*` 7) from the verify run's `cairn test artifacts scenario-shapes`, `### As built`, `cairn lint`, `finish`. README: nothing expected. No frame has been opened for review; I opened one crop of `mirror-wireframe` (vertex labels on, created faces orange, welded seam on the x = 0 edge: as intended).
- **Surprising:** `clear` logs a NullReferenceException from `RenderPump.ShowMesh` -> `MeshReport.Create` ("The current mesh could not be put in the scene") on an empty model, 3 times in the run; the call itself succeeds. Possible engine need; not recorded as one yet.
