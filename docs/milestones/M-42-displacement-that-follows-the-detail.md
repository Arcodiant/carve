---
description: >-
  Displaced surfaces get vertices where the height field has detail, edges along its features, and few vertices where it is flat
---
# M-42 — Displacement that follows the detail

**Status:** Active

**One-liner:** *Displaced surfaces get vertices where the height field has detail, edges along its features, and few vertices where it is flat*

## What this milestone delivers

Today `tessellate` (T-237) places its new vertices on an equilateral lattice at `max_edge` spacing, refined by edge
length alone, and `displace` (T-223) then reads one height per vertex. The vertices know nothing of the height field:
detail between them is lost, a feature crossing the lattice at an angle comes out as a staircase, and flat areas get
as many vertices as busy ones. This milestone makes the mesh follow the field:

- **Error-driven refinement** (T-274): triangles are split where the field departs from the flat triangle by more
  than a tolerance in metres, between `min_edge` and `max_edge`. Busy areas get dense and flat areas stay coarse.
- **Height-fitting edge flips** (T-275): each pair of displaced triangles keeps the diagonal that fits the field
  better, so ridges and valleys run along edges.
- **Feature-line constraints** (T-276): for hard-edged fields (tiles, bricks, gaps), the contour at a height
  threshold is traced and inserted as constraint edges, so a step is crisp rather than a sawtooth slope.
- **Quadric decimation with a pinned border** (T-277): the other route. Displace densely, then collapse edges by
  quadric error down to a tolerance or face budget.

How these are reached (arguments on `displace`, on `tessellate`, or a tool of their own) is D-9's open question and
is settled with the person before T-274 starts.

## Done when

On a fixture built in Carve's own tests (a flat slab with its top in a group, and a height field that is flat over
half its area and holds a diagonal ridge and a square step in the other half):

- Refined and displaced at a tolerance, the surface is within that tolerance of the field at sample points across
  the group, except where `min_edge` stopped refinement (reported). The flat half holds no more vertices than a
  uniform `tessellate` at `max_edge` would put there, and the whole group fewer than a uniform `tessellate` at
  `min_edge`.
- After the flips, no edge crosses the ridge line where a flip could have put that edge along the line instead, judged
  for edges at least one texel of the field long, an edge crossing only where each of its ends is more than a quarter
  texel from the traced ridge: finer than that, the field cannot place the ridge (the person, 2026-12-01, T-279).
- With the feature level set at the step's height, the step's contour lies on mesh edges.
- Decimating a dense displaced copy to the same tolerance leaves its border vertices and every face outside the group
  unmoved and the mesh closed.
- In every case, faces outside the group are unmoved and unsplit (only given border points in their loops, as
  T-237 does), and the mesh is closed with no new `check` warnings.

## Open at planning

- D-9: where refinement lives, and the budget when the count cannot be predicted.
- Order: T-275 and T-276 depend on T-274 (they touch the same refinement and `displace` code). T-277 is independent
  of them in code but is measured against T-274's result.

## Required tasks

- [ ] [T-274](../tasks/T-274-error-driven-refinement-for-displacement.md) — Split triangles where the sampled height differs from the flat triangle by more than a tolerance, between min_edge and max_edge, the border still shared with neighbours
- [ ] [T-275](../tasks/T-275-height-fitting-edge-flips-after-displace.md) — Choose each triangle pair's diagonal by height error so ridges and valleys run along edges instead of a lattice staircase
- [ ] [T-276](../tasks/T-276-feature-line-constraints-from-a-height-threshold.md) — Contours of the height field at a threshold, traced in UV space, inserted as constraint edges before refinement so hard steps come out crisp
- [ ] [T-277](../tasks/T-277-quadric-decimation-with-a-pinned-border.md) — Collapse edges of a densely displaced region by quadric error down to a tolerance or face budget, keeping its border so neighbours stay closed
- [ ] [T-279](../tasks/T-279-flips-tested-against-the-field-s-ridge-crest-and-a-ridge-in-the-cuts-frames.md) — Test T-275's flips against the ridge crest traced from the field, and show a ridge in the Cuts frames instead of noise

## Retrospective

Written 2026-12-01, before the person's go; the rebase, refactor pass and review after it are under *After the go*.

**As planned.**

- **The four techniques are reachable through `displace` and one new tool.**
  - `displace` takes `refine` {`tolerance`, `max_edge`, `min_edge`, `feature_level`} (T-274, T-276). It refines, flips
    (T-275) and displaces in one edit and one undo step, and reports `over_tolerance`.
  - `decimate` (T-277) is a tool of its own.
  - The person settled D-9's open questions at the start: refinement on `displace`, and decimation as its own tool.
    T-274 settled the third: the vertex budget is the 200,000 hard stop alone, refused with nothing changed.
- **The *Done when* is held by Core tests on `TestMeshes.DetailSlab()`/`DetailField()`**, a 4 x 4 x 0.5 slab with a
  flat half, a diagonal ridge and a square step:
  - the refined surface within tolerance on a 100 x 100 grid, except the pinned rim and triangles `min_edge` stopped;
  - the flat half no denser than uniform at `max_edge`, and the whole top under a quarter of uniform at `min_edge`;
  - the ridge test (as reworded, below);
  - the step's contour within 0.005 of a mesh edge with `feature_level`;
  - decimation within tolerance of the dense surface by true distance, with the border and outside faces unmoved;
  - in every case: closed, neighbours unmoved and unsplit, no new warnings.
- **Content:** four Cuts stages (`RefineStage`, `DecimateStage`, `FlipStage`, `FeatureStage`), the `displace`
  description, `help` and README, and the new `decimate` tool's description and README entry.
- **`cairn milestone M-42 verify`** (2026-12-01): every check passes but `review`, which is written after the person's
  go. 5 of 5 members are done and merged; 35 suites pass, 27 ran and 8 carried.
- **The order held.** T-274 and T-277 ran side by side, then T-275 and T-276. Their rebase conflicts were in
  `Displace.cs`, `CutsStages.cs`, the README and the `displace` description, and each member resolved them itself.
- **Models:**

  | Member | Model | Agents (calls) |
  |---|---|---|
  | T-274 | Opus 5.5 | 3 (67, 68, 43): two hand-offs at the call checkpoint |
  | T-277 | Sonnet 5.5 | 1 (63) |
  | T-275 | Sonnet 5.5 | 1 (49) |
  | T-276 | Sonnet 5.5 | 1 (85, past the checkpoint without a hand-off) |
  | T-279 | Sonnet 5.5 | 3 (26, 19, 23): two hand-offs, each on a decision for the person |

  Sonnet held on the concrete members' code. Its one costly slip was T-275's test: it replaced the *Done when*'s exact
  check with a proxy and landed without asking, and T-279 was added to put that right.

**Not as planned.**

- **T-279 was added mid-milestone** (the person, 2026-12-01). T-275 landed with two problems:
  - its ridge test was a proxy ("misfit diagonals drop under a quarter");
  - its Cuts frames were noise, on the belief that a scenario cannot hold a field. T-276 then showed one can, with a
    `.texgraph` written into the run folder.

  T-279 wrote the exact test, and it failed at `min_edge` scale. Every miss was an edge shorter than one texel of the
  64 x 64 field, which cannot place the ridge that finely. The person ruled twice:
  - judge the test only for edges at least one texel long;
  - count an edge as crossing only where both its ends are more than a quarter texel from the traced crest.

  The *Done when* now says both, and the test asserts zero misses. **At that scale the test cannot tell flipped from
  unflipped** (0 misses either way). Below it, flips cut the misses from 37 to 28 of 152 crossing edges. So flips are
  shown to break nothing that can be resolved, and to help only a little below the texel.
- **The person ruled five times:**
  - D-9's two open questions;
  - the vertex budget;
  - T-274's tolerance test: an independent grid kept, the error measure raised from 7 to 25 samples a triangle, and a
    narrowed test refused;
  - T-275's gaps: T-279, plus a minimum-angle guard filed off-milestone as T-280.

  Rulings from Waystone's filter, not the person, for the person to confirm or overturn:
  - With `pin_border`, refinement may split border edges, and a drop one small triangle wide down to the pinned border
    is accepted. A slope is T-263's (`falloff`).
  - In T-279, a crest-aware tie-break, which was tried, did not help, and was reverted.
- **T-274 fixed two real bugs found by its tests:**
  - the `max_edge` pass flipped and re-split, adding 23 vertices across the flat half; that pass now splits without
    flipping;
  - the pinned rim left 0.4 m triangles sloping instead of dropping.

  25 samples a triangle with a per-triangle cache keeps refine at 283 ms on the fixture.
- **Both members wrote the fixture**, under the names the briefs gave. Git merged the two copies silently, and T-274
  adapted to T-277's.

**Never verified.**

- **No tool was run by hand on a real model**, only through the tests and scenarios.
- **Nothing was measured near the 200,000-vertex budget**, on refine or on decimate's dense pass.
- **The shaded frames are close to illegible** (a whole-milestone frame check, Sonnet 5.5). `refine-*-shaded`,
  `decimate-shaded` and `feature-*-shaded` are pale on pale, and their before/after differences cannot be seen. The
  wireframes do carry the milestone. `refine-refined-wireframe` shows "fewer" more clearly than "denser where busy".
- **The width of the drop at the pinned rim** was judged from pixels, never measured.
- **T-275's `verify` paste was trimmed** to `cairn lint: clean` and `VERIFY PASS`; the milestone's verify covers it.

**Known and left.**

- [T-281](../tasks/T-281-legible-shaded-frames-for-the-cuts-displacement-stages.md) (P3, off-milestone): the pale shaded frames, filed at the person's go.
- [T-280](../tasks/T-280-a-minimum-angle-guard-on-height-fitting-flips.md) (P3, off-milestone): flips on noise make
  slivers.
- T-263 (`falloff`) is the gentle slope to a pinned border.
- Four edge cases, not handled:
  - A vertex touching an unselected face only at a corner is pinned by `displace` but not by refine's error measure.
  - A contour within 1e-5 m of a loop edge is not special-cased.
  - `decimate` locks both ends of every hard edge, so a flat-shaded mesh barely decimates.
  - Its error bounds the distance to the collapsed triangles' planes, not to the original surface.
- The `displace` description now carries clauses from three members; the next clause must re-measure it against 3,686.
- Worktree folders `branches/task/T-274`, `T-275`, `T-276`, `T-277` and `T-279` could not be removed by `finish` (each
  was the agent's working directory) and are unregistered. Frame copies are in `D:\tmp-t277` and `D:\tmp-t277b`. Both
  are for the person to delete.
- **Test report** (`cairn test report --since 1d`):
  - no flakes;
  - `scenario-cuts` ran 140 times a week with 3 failures, all members' work in progress, since every M-42 stage lives
    in it;
  - `server-unit` had 2 failures, also work in progress.

  Nothing to file.

**After the go** (2026-12-01 to 12-02).

- **Rebase onto `main`** (Sonnet 5.5): clean but for the README. `main`'s T-278 had moved tool docs into `guide/`, and
  each member's doc change was re-applied there.
- **Refactor pass** (Opus 5.5, `b2505db1`): 198 lines out, 142 in. The four new Cuts stages share `Slab.cs`; one
  border helper in `Displace.cs`; `FaceStyle.KeyOf` shared by flips and decimation. No behaviour change.
- **Review: three rounds, every reviewer claude-opus-5-5.**
  - **RV-126** (three reviewers, split by area plus the whole diff): 20 findings, 9 important. 19 fixed by three
    fixers, refine and decimation on Opus 5.5 and docs on Sonnet 5.5. One skipped and filed as
    [T-282](../tasks/T-282-refine-measures-its-error-along-the-direction-displace-moves-each-point.md): refine's error
    direction without an axis.
  - **RV-127** (two reviewers): 5 findings, all fixed in `a79d4d37`. The important one was RV-126's doubled-face
    finding, whose fix had seen only selected faces.
  - **RV-128** (one reviewer): no findings.
- **The person ruled twice more:** fix refine's speed inside M-42, and leave pinned-rim triangles out of
  `over_tolerance`. **Waystone's filter ruled, for the person to confirm:** fix decimate's speed inside M-42 too.
- **Speed near the 200,000 budget**, both held by timing tests in the new `core-regression` suite:
  - refine: 297 s to 9.2 s on the 6 x 6 case, meshes byte-identical;
  - decimate: 269.5 s to 9.1 s, by a new tie-break (fewest neighbours first). Its output changed, 4,676 to 4,610 faces
    on the timing case, with every guarantee test passing.
- **A bug no reviewer named:** T-275's flips flipped away T-276's feature-line edges (0.910 of the outline on edges
  instead of 1.000), fixed in `68b1b463`. It came out only when `FeatureStage`'s check, which could not fail, was
  made able to: on the 0.5 grid plain refine already followed the step, so the step was moved off it. The *Done when*
  for feature lines had been held only on a fixture where the flips left the step alone.
- **Also fixed:** `displace` with `refine` returned every new id in full (now short at `summary`, as `tessellate`);
  decimation lost queued candidates, was quadratic on a large group, and could double a face; its promised refusals
  had no tests.
- **Filed:** [T-281](../tasks/T-281-legible-shaded-frames-for-the-cuts-displacement-stages.md) (the pale shaded
  frames, at the person's go) and T-282 (above).

**What the next plan should do differently.**

- **Write the exact test's tolerance into the *Done when* at planning**, in the units the data can resolve (texels of a
  field, not metres). Both of T-279's extra rounds went on finding that a geometric "along" was
  finer than the field could resolve.
- **Say in a Sonnet brief that a *Done when* test may not be replaced by a proxy without asking.** T-275 did it and
  landed.
- **Give a scenario's shaded frames a contrast check** (a darker material or a lower light), or leave them out: all five of
  this milestone's shaded frames are too pale to show their point.
- **Give a member's *Done when* test a case where every later pass runs.** T-276's feature lines held on a fixture the
  flips never touched; the bug showed only once a later member's pass ran over them.
- **Time each tool near its budget in the member that adds it.** Both refine and decimate were minutes near 200,000,
  found only at review.
