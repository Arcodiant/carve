---
description: >-
  Bulge.Apply in Carve.Core moves a face selection along one axis by a membrane solved over its outline, zero on the rim, with profile dome or smooth and a signed depth or rim angle, keeping ids, UVs and materials
---
# T-356 — Bulge in the Core: a membrane shape over a selection with its rim fixed

**Status:** Done

**Pri:** P1

**Milestone:** M-45

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit

## Goal

An engine-free edit that bends a face selection into a dome or a dish of a stated signed depth, or a stated rim
angle, along one axis. Every vertex on the selection's rim stays exactly where it was. Only positions change.

## Scope

- **`src/Carve.Core/Bulge.cs`**, beside `Displace.cs`: `Bulge.Apply(mesh, faces, BulgeShape shape, Vector3? axis,
  out BulgeReport? report)`. It returns an `EditResult` like `Displacement.Displace`.
  - `BulgeShape` carries `Profile` (`Dome` or `Smooth`) and exactly one of `Depth` (metres, signed) or `RimAngle`
    (degrees, signed). Positive is outward along the axis; negative dishes in.
  - `BulgeReport` carries, per patch: the depth made, the rim angle, the axis used, and the vertex count. It also
    holds the warnings.
- **Patches.** The selected faces are split into edge-connected patches. Each patch is solved on its own, with its
  own default axis, and given the same depth or rim angle.
- **The rim** of a patch is every corner that is also a corner of a live face outside the selection, plus every
  vertex on an open boundary edge of the patch. This is `displace`'s `pin_border` border plus open edges. Move
  `Displacement.Border` to a shared internal helper rather than copying it. Rim vertices are never written to, so
  they are unmoved bit for bit.
- **Axis.** By default, the patch's area-weighted face normal, normalised. A given axis is normalised. A zero or
  non-finite axis is refused. Every vertex of the patch moves along that one axis.
- **The membrane.** Project the patch's vertices onto the plane across the axis. Triangulate each face with
  `Triangulator`; faces that hold holes keep them. Solve the Poisson problem −Δu = 1 with u = 0 on the rim, using
  the cotangent Laplacian and lumped areas. Use a sparse conjugate-gradient solver written in the Core, iterated to
  a relative residual of 1e-10. There is no solver in `Carve.Core` today; `UnwrapLscm` has its own. This makes û =
  u / max u over the patch's vertices, and R = 2·sqrt(max u), the equivalent radius: exact for a disc, where u =
  (R² − r²)/4.
  - The planning probe (2026-12-18, scipy, a 9 mm disc at a 1 mm lattice) gave a shape within 0.25 % of depth of
    the exact paraboloid. A 300 × 225 mm rectangle came out within 0.08 % of depth between a 10 mm and a 2.5 mm
    tessellation.
- **Profiles.** d is the signed depth.
  - `Dome`: offset(v) = sign(d)·(sqrt(Rs² − R²·(1 − û)) − (Rs − |d|)), with Rs = (R² + d²) / (2|d|). On a disc this
    is the spherical cap through the rim with depth d. It meets the rim at an angle.
  - `Smooth`: offset(v) = d·(3û² − 2û³). It meets the rim flat and is flat at the top.
  - The deepest vertex (û = 1) moves exactly d. You may refine the formulas, but keep that property and the two
    Done-when tolerances below, and record what changed under `### As built`.
- **`rim_angle`, on the continuous surface** (ruled by the person). This is the slope, against the plane across the
  axis, of the ideal surface where it leaves the rim, not of the mesh's own rim triangles. Estimate |∇û| at the rim
  from the solved field: for example, at each rim vertex, a least-squares fit of û along the inward direction over
  its ring, extrapolated to the edge. Take the steepest over the rim. For a `rim_angle` call, solve for the depth
  that gives that angle (for `Dome`, by bisection on |d|), then apply it. The report gives both.
- **Refusals**, each a `MeshError` naming its argument, with nothing changed:
  - no faces, or an unknown or dead face;
  - both `depth` and `rim_angle`, or neither;
  - `depth` zero or not finite;
  - `rim_angle` zero, not finite, or at or past ±90;
  - `rim_angle` with `Smooth` ("meets the rim flat; give depth, or profile dome");
  - a `Dome` with |d| > R (past a hemisphere), naming the patch's largest depth;
  - a patch with no vertex off its rim ("tessellate it first, e.g. max_edge <a tenth of 2R>").
- **Warnings** (the call succeeds):
  - A patch is coarse when its longest edge is over a quarter of 2R, i.e. fewer than 4 edges across. The warning
    names `tessellate` with a max_edge of 2R/10.
  - Selected faces of four or more corners will go non-planar; the warning names them as `check` would and points
    to `tessellate`.
- **Budget**: refuse a selection over 200,000 vertices before any work, as `tessellate` does. Time the solve at the
  budget in this task (lesson of M-41 and M-42). Report the time under `### As built`. Write no wall-clock assert in
  a `unit` test.
- **Tests**, `tests/Carve.Core.Tests/BulgeTests.cs`, `Tier` `unit`. Fixtures are made with `Tessellation` in the
  test:
  - **Disc** (a cylinder's cap, r = 9 mm, tessellated at 1 mm), dome at d = −0.7 mm:
    - every vertex is within **0.5 % of |d|** of the spherical cap through the rim with depth d (ruled by the
      person);
    - the deepest vertex is at d within 1e-6 m;
    - every rim vertex is unmoved bit for bit;
    - `rim_angle` is within **1 %** of the cap's analytic rim angle, asin(R / Rs).
  - **Panel** (0.30 × 0.225 m, tessellated at 0.01), dome at d = +4 mm:
    - the same depth and rim checks;
    - the rim angle read at 0.01 and at 0.0025 tessellation agree within **1 %**.
    - Planner's default, from the probe's 4 % spread on rim triangles. If the estimator cannot hold it, stop and ask
      the person; do not loosen it.
  - **`rim_angle` round trip**: a `rim_angle` call then reports that angle within 0.01°.
  - **Smooth**: zero slope at the rim, and the deepest vertex at d.
  - **Turned**: the panel turned 30° about two axes gives the same offsets, measured along its axis (M-5 lesson:
    test input off the axes).
  - **Two patches** in one call: each gets its own axis, and each gets depth d.
  - **Kept as they were**: ids, faces, UVs, seams, groups, colours, materials and weights.
  - **Undo**: one edit, and `undo` restores the mesh bit for bit.
  - **Refusals**: every refusal and warning above, each by its argument name.
  - **Thin input**: a near-degenerate (very thin) patch refused or handled by name, never with an internal error.

## Notes

- **Ruled by the person at planning (2026-12-18):**
  - a new edit, not a `displace` mode;
  - the membrane is solved over the outline, along one axis;
  - the profiles are `dome` and `smooth`;
  - `depth` or `rim_angle`, with `rim_angle` refused with `smooth`;
  - `rim_angle` is read on the continuous surface;
  - the dome is within 0.5 % of depth of a spherical cap on a round outline;
  - patches are solved each on its own;
  - the coarse warning is under 4 edges across;
  - a patch with no vertex off its rim is refused, naming `tessellate`.
- **The 1 % rim-angle numbers are the planner's**, set from the probe, and go back to the person if they cannot
  hold. A Done-when test may not be replaced by a proxy without asking. A rule the spec does not settle goes back to
  the person rather than landing.
- **This task decides the Core API that T-357 builds on** (the `Bulge.Apply` signature, `BulgeShape`, and
  `BulgeReport`'s fields and warning wording), and the solver. It is design-heavy: give it Opus, and expect two
  agents (a hand-off at the 60-call checkpoint).
- **Write under `### As built`, for T-357:**
  - the signature;
  - the report's fields;
  - every refusal's exact text;
  - the time at the budget;
  - the formulas as built.
- **Files**: `Bulge.cs`, a solver file, `Displace.cs` (only to share `Border`), and `BulgeTests.cs`. No other task
  in this milestone touches `Displace.cs`.

### As built

Built by Opus 5.5 (2026-12-20). Files: `src/Carve.Core/Bulge.cs`, `src/Carve.Core/SparseSolver.cs` (the solver),
`src/Carve.Core/Displace.cs` (only `Border`, now `SelectionBorder.OutsideCorners` in `Bulge.cs`, shared), and
`tests/Carve.Core.Tests/BulgeTests.cs` (34 cases, `unit`). No user docs changed: nothing reaches a user or an agent
until T-357's tool.

**The API, for T-357.**

- `EditResult Bulge.Apply(PolygonMesh mesh, IReadOnlyCollection<int> faces, BulgeShape shape, Vector3? axis, out BulgeReport? report)`.
  One edit; `MovedVertices` are the vertices off every patch's rim, ascending; nothing new, nothing deleted.
  `report` is null on a refusal.
- `enum BulgeProfile { Dome, Smooth }`.
- `record BulgeShape(BulgeProfile Profile, double? Depth = null, double? RimAngle = null)`: depth in metres, rim
  angle in degrees, both signed, positive outward along the axis.
- `record BulgeReport(IReadOnlyList<BulgePatch> Patches, IReadOnlyList<string> Warnings)`; patches in order of their
  lowest face id.
- `record BulgePatch(IReadOnlyList<int> Faces, Vector3 Axis, double Depth, double RimAngle, double Radius, int Vertices, int Moved, int Iterations)`:
  the faces (ascending), the unit axis used, the signed depth made at the deepest vertex (for a `rim_angle` call,
  the depth solved for), the signed rim angle in degrees (0 for smooth), R = 2·sqrt(max u), every vertex of the
  patch (rim included), those off the rim, and the CG steps.
- `Bulge.Budget` = 200,000 vertices; `Bulge.Tolerance` = 1e-10.

**Refusals**, each a `MeshError(element, message)` with nothing changed (`<name>` is `patch <i> (faces <up to 10 ids>[ and <n> more])`):

| element | message |
|---|---|
| `faces` | `is empty: nothing to bulge` |
| `faces[n]` | `UnknownElements`' own text (unknown or deleted face) |
| `depth` | `and rim_angle are both given: give exactly one` |
| `depth` | `or rim_angle is needed: give exactly one` |
| `depth` | `is not finite` / `is zero: nothing would change` |
| `rim_angle` | `is not finite` / `is zero: nothing would change` / `<a> is at or past ±90 degrees: a dome is at most a hemisphere` |
| `rim_angle` | `is not for profile smooth, which meets the rim flat; give depth, or profile dome` |
| `profile` | `<n> is not dome or smooth` (an undefined enum value) |
| `axis` | `is not finite` / `is zero: it gives no direction` |
| `faces` | `hold <N> vertices, over the budget of 200,000 a bulge solves; select fewer faces` (before any work) |
| `faces` | `<name> is closed: it has no rim to hold fixed; leave a face out of the selection` |
| `axis` | `is needed for <name>: its faces' normals cancel, so it has no normal to move along` |
| `axis` | `<name> folds over itself across the axis: <k> of its triangles face away from it; give an axis the whole patch faces, or select less` |
| `axis` | `<name> has no area across the axis (it lies along it); give an axis the patch faces` |
| `faces` | `<name> has no vertex off its rim: tessellate it first, e.g. max_edge <2R/10>` |
| `faces` | `<name> is too thin to solve across the axis; select a wider patch, or tessellate it` |
| `rim_angle` | `cannot be read on <name>: its rim has no edge to leave by; give depth` |
| `depth` | `<d> is past a hemisphere on <name>: its largest dome depth is <R> m` |

**Warnings** (the call succeeds):

- `<name> is coarse: its longest edge is <L> m, over a quarter of its width 2R = <2R> m (fewer than 4 edges across); tessellate it first, e.g. max_edge <2R/10>`
- `faces of four or more corners went off their planes: <check's lines for those faces, from MeshReport and MeshWarningGroups.Lines, joined by "; ">; tessellate them first so every face stays flat`

**The formulas as built.**

- Rim: every patch vertex that is a corner of a live face outside the *patch* (not only outside the selection, so
  two patches meeting at a vertex both hold it), plus both ends of every edge exactly one patch face uses.
- Axis: Σ face normal × face area, normalised; a given axis normalised. Projection onto (e1, e2) across it, in double.
- Membrane: each face by `Triangulator.TriangulateFace`; P1 stiffness (cotangent weights, half the cotangents of
  the two opposite angles) and lumped areas (a third of each triangle to each corner); K_II u = b_I solved by
  Jacobi-preconditioned CG (`ConjugateGradient`, `SparseSymmetric`) to ‖r‖ ≤ 1e-10 ‖b‖. û = u / max u, R = 2·sqrt(max u).
- Dome: offset = sign(d)·(sqrt(Rs² − R²(1 − û)) − (Rs − |d|)), Rs = (R² + d²)/(2|d|); Smooth: d·(3û² − 2û³). The
  deepest vertex is given exactly d. As specified, unchanged.
- Rim slope g = max |∇û| on the rim, from the **consistent boundary flux** (the weak form's residual at a rim vertex,
  Σ w·u_j + b_r, is ∫ ∂u/∂n φ_r over the boundary): at each rim vertex on a rim edge, the flux of the rim vertices
  within 2 × the mean length of the edges leaving the rim, over their share of rim length, divided by max u. A
  single vertex's flux was 9 % high on the disc (its rim edges 0.22 mm against a 1 mm lattice); the window of
  two inward edge lengths brought it to 0.5 %. This replaces the spec's example (a least-squares fit along each
  rim vertex's inward ring); it is still read from the solved field on the continuous surface.
- Dome rim angle: atan(R²·|d|·g / (R² − d²)) (90° at |d| = R), signed by d. On a disc, g = 2/R and this is
  asin(R/Rs). For `rim_angle` the depth comes in closed form, |d| = 2tR / (Rg + sqrt(R²g² + 4t²)), t = tan|angle|,
  rather than by bisection: the same root, exact. A rim angle under 90° never gives |d| > R.
- With no vertex off the rim there is no solve, so the max_edge suggestion uses 2R ≈ 4A/P (area over perimeter of
  the projected outline; exact for a disc).

**Measured** (core-unit, Debug): disc (r 9 mm, 256 sides, tessellated at 1 mm, 573 vertices, d −0.7 mm): worst
0.224 % of |d| off the spherical cap; rim angle −8.938° against the cap's −8.895° (0.49 %). Panel (0.3 × 0.225 at
d +4 mm): R 0.13772, rim angle 4.3533° at 0.01 (1,445 vertices) and 4.3596° at 0.0025 (15,367): 0.14 % apart. Smooth on the
panel at 0.0025: steepest edge slope leaving the rim 0.0078 against the dome's 0.0756.

**Time at the budget** (Release, this machine, other tests running beside it): the panel tessellated at 0.00066,
188,697 vertices, 1,347 CG steps, `Bulge.Apply` 9.0 to 10.0 s. The panel tests take about 1 to 2 s each in Debug
under the parallel run (the 0.0025 tessellation itself is most of it).

**Not settled by the spec, chosen here** (to confirm): the extra refusals (a closed patch, normals that cancel, a
patch folded across its axis, a patch with no area across it, a solve that fails); the rim taken per patch; the
4A/P estimate of 2R where no solve is possible; the windowed flux estimator and its window of 2 edge lengths.

**RV-180, round 1 (Opus 5.5, 2026-12-21).** The person's rulings of 2026-12-21, and the review's other findings:

- *Fold.* A fold is a mix of triangle orientations across the axis. A patch whose triangles all turn the other way (a
  given axis against its faces) is not folded: its projection is mirrored (x and y swapped, every length and angle kept,
  so the membrane is the same) and it is bulged along the axis as given, depth positive along it. So `axis -Y, depth
  +0.004` moves the panel as `axis +Y, depth -0.004` does, and one axis over two opposite-facing patches moves both along
  it. The refusal now reads `<name> folds over itself across the axis: <k> of its <n> triangles face the other way from
  the rest; give an axis the whole patch faces, or select less`, k the smaller count. `BulgeShape`'s doc says how a
  given axis reads.
- *`rim_angle` on a non-convex outline is refused* (`rim_angle`: `cannot be held on <name>: <why>, where the rim's slope
  has no finite value and the angle would grow as the patch is tessellated finer; give depth`), with nothing changed;
  `depth` is allowed. The rule, on the patch's triangles projected across the axis and turned counter-clockwise: the
  outline is the triangle edges only one triangle uses, each directed with the patch on its left. It is refused when
  that outline is more than one loop (a hole, an inner rim: "its outline has a hole (an inner rim)"), when a vertex on
  it has more than one outline edge in or out ("its outline touches itself at vertices[v]"), or when it turns
  clockwise (inward) by more than `Bulge.ReentrantTurn` = **1 degree** at a vertex, the angle between the edge in and
  the edge out ("its outline turns inward by <a> degrees at vertices[v] (a re-entrant corner)"). A tessellated straight
  edge turns only by float noise (the panel at 0.05, 0.01 and 0.0025 is held) and a rounded convex outline never turns
  inward, so neither trips it; the singularity it guards (u ~ r^(pi/alpha) at an interior angle alpha) is at
  r^0.995 for a 1 degree turn, too weak to move the reading. Checked before the solve.
  RV-184, the person's ruling of 2026-12-21: vertices are floats, so far from the origin the outline's own rounding turns a fine
  round rim by more than 1 degree (the 9 mm, 256-sided disc was refused at 100 m, 1.62 degrees). A turn now counts as inward only past
  the larger of 1 degree and 2 s over the shorter of its two edges, s the float spacing at the largest absolute coordinate on the
  outline (`Bulge.GridSpacing`). The disc is held at 100 m and 1000 m and an L at 1000 m is still refused; the cost is that far
  from the origin a small inward corner on a fine outline may go unread, which `bulge`'s help Reference says.
- `Window` is `const`. The tests added: the fold refusal, an axis against the faces, two opposite patches under one
  axis, the L and the holed square refused, a convex square, the disc and the panel (0.05, 0.01, 0.0025) held, the
  threshold (0.5 degrees held, 2 refused), `rim_angle: cannot be read` (a doubled fan whose rim is one corner), the
  undefined profile, the coarse warning's 2R/4 and 2R/10 on grids 2 to 6 across and the no-vertex refusal's 4A/P,
  smooth as d(3û² − 2û³) of the dome's membrane at every vertex, and smooth's rim slope falling with the edge length
  under 3|d|(1.1g)²L. "Too thin to solve" is not reached by any mesh `PolygonMesh` accepts (it refuses the strip's
  faces as zero area from about 1e-9 wide, and every wider one solves), so the thin theory now asserts what does
  happen: the dome refused past its hemisphere, smooth bent.

