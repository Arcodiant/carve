---
description: >-
  scenario-shapes gains a stage for rotate and scale on an L-block about a tilted axis and one for mirror with its new faces highlighted, every pixel worked from the geometry
---
# T-214 — Rotate, scale and mirror stages

**Status:** Done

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

### As built

*Model: Sonnet (claude-sonnet-5-5), across two sessions.*

- **Files:** `TurnStage.cs`, `MirrorStage.cs`, `TurnMirrorChecks.cs`, `TurnMirrorPlan.cs` (pure plan, linked into the Core test project and `tests.json` core-unit inputs), two lines in `ShapesStages.cs`, `tests/Carve.Core.Tests/TurnMirrorGeometry.cs` (4 tests). `PrimitivesStage.cs` and T-213's baselines untouched. README: no change.
- **Filter's answer 1, twisted quads (for the person to confirm or overturn):** the Cuts displace rule. `TurnMirrorChecks.Agreed` keeps a probe only where the nine pixels of `Seen`'s stencil show the same first face under both triangle splits of every quad (a twisted quad's triangles count facing either way) and that face is the one the flat ray test names. Planar faces stay on `Solid.Seen`. Probes removed (of 363 per frame) by the ambiguous strip near a diagonal, including the ~30 that disagreed before: turn-rotated-front 29, turn-rotated-back-right 51, turn-rotated-wireframe 32, turn-scaled-front 19, turn-scaled-back-right 35. Floor of 40 sure probes kept. Guard: every one of those five frames keeps 4 sure probes on the four twisted side quads (6, 7, 8, 9) themselves, and a frame with none notes a failure.
- **Filter's answer 2, 45 degree edge (for the person to confirm or overturn):** at the front camera edge 3-7 sat near 45 degrees and peaked at 210 (Edge is 237) in two stretches, 27 below. `turn-rotated-wireframe` now looks from (0.16, 0.3, 1) so no checked edge is within 5 px of 45 degrees; Shed's `Line` rule and T-213's 5-px skip are unchanged. The view still shows the four moved vertices and the twisted arm. `Stars` now counts a vertex in sight when a point 5% inside a face that holds it is the first thing its ray meets (the corner itself is ambiguous). At 0.12 instead of 0.16, vertex 11's star (a 2.6 px arm at the silhouette) peaked at (226,174,82) against Orange, off by 29; the star check is sub-pixel anti-aliasing luck at this arm size (2% of radius, CrateLooks' rule), which the person may wish to know.
- **Breaks (scenario side, `CARVE_SHAPES_BREAK`):**

  | break | caught by |
  |---|---|
  | `turn-sign` | `rotate: vertex 8..11 is ..., expected ...` (4 checks, positions of the turned end face) |
  | `pivot` | `rotate: vertex 8..11` positions (4 checks) |
  | `mirror-order` | `mirror: created vertices` and `created faces` in descending order, then vertex positions (117 checks) |
  | `weld` | `mirror: vertices: expected 24, got 20`, `welded: expected 0, got 4 [0 3 4 7]`, created vertices (25 checks); a guard so a missing vertex id is a check, not an exception |

- **Frame review (a subagent opened all 15: `turn-*` 8, `mirror-*` 7):** each does what was meant; undone front matches before. Observations only: three of four highlight stars are visible and small in `turn-rotated-wireframe`; `mirror-wireframe` is near head-on with crowded labels at the lower left (3-7-4 seam shown welded); the stage is T-214's own view, left as is. No frame goes to the person (no choice passes the three tests); new goldens approved on the review alone.
- **Product bug, outside scope, not fixed (for the person to file):** `clear` on an empty model logs a NullReferenceException from `RenderPump.ShowMesh` -> `MeshReport.Create` ("The current mesh could not be put in the scene"); the call itself succeeds. Not an engine need.
- Stdout of the scenario belongs to MCP: a `Console.WriteLine` fails the run; the filter's counts are on stderr.

- 2026-11-29 (RV-112): the turned wireframe no longer skips the moved vertices' edges, so `rotate`'s changed edges are checked, and `mirror-wireframe` no longer skips the welded ones (`Clear` covers the labels); the fold refusal's text ("is self-intersecting") is required in `TurnStage` and `TurnMirrorGeometry`.
- 2026-11-29: this task's wireframe line rule (Shed's `Line` per fifth with the axis/45 degree skips) was replaced in `scenario-shapes` by the presence rule `ShapesChecks.Present` (brightest pixel nearer the line colour than Fill) in T-215, by the person's decision; the skips are gone. An own-colour test (a pixel nearest its own colour among Fill, Edge and Orange, `ShapesChecks.Holds`) was added the same day (T-215's As built).
