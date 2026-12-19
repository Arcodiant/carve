---
description: >-
  Bulge.Apply in Carve.Core moves a face selection along one axis by a membrane solved over its outline, zero on the rim, with profile dome or smooth and a signed depth or rim angle, keeping ids, UVs and materials
---
# T-356 — Bulge in the Core: a membrane shape over a selection with its rim fixed

**Status:** In Progress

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
