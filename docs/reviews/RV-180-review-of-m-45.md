---
description: >-
  Review of M-45
---
# RV-180 — Review of M-45

**Status:** Answered

**Reviews:** M-45

**Round:** 1

**Previous:** —

**Diff:** 9ced18e34a88cf5356dd701d6c47bce72d356592 against origin/main

**Reviewer:** claude-opus-5-5 (three reviewers: the Core edit and tool; the Cuts scenario stages; the whole diff)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: the Core edit and the bulge tool (claude-opus-5-5)

### An explicit axis that points away from the patch's normal is refused as "folds over itself"
**Where:** `src/Carve.Core/Bulge.cs:203`
**Rubric:** correctness
**Severity:** major
The fold test counts every projected triangle with `cross < 0` as folded. But `Basis(axis)` gives a right-handed (e1, e2, axis) frame, so when a given `axis` points against the faces' normal, *every* triangle comes out clockwise, and the whole patch is refused. The membrane itself does not depend on orientation, so the only real fold is a mix of signs. Failing case (scratch probe): the panel's top tessellated at 0.01, `axis = -Y`, `depth = 0.004` is refused with `axis: patch 0 (...) folds over itself across the axis: 2780 of its triangles face away from it`, and that is all 2,780 of them. With `axis = +Y`, `depth = -0.004` the same surface is accepted. The tool's description says `axis` is "a fixed direction [x, y, z] to move along" and "positive moves along the axis", so `{"axis":[0,-1,0],"depth":0.004}` is a natural call, and the error it gets is misleading. One shared `axis` across two opposite-facing patches (a slab's top and bottom) has the same problem: one of the two is always refused. The fix: refuse only when the signs are mixed, and flip the basis (or the sign) when every triangle is clockwise. No test covers this refusal at all (see below).
**Outcome:** fixed

Fix: only a mix of triangle orientations across the axis is a fold; a patch facing wholly away from a given axis is bulged along the axis as given, tested for depth, rim_angle and two opposite patches under one axis (1f2195d2)

### `rim_angle` changes with tessellation on any outline with a re-entrant corner (an L, or a hole in the selection)
**Where:** `src/Carve.Core/Bulge.cs:279` (with `Steepest`, `:330`); claim at `src/Carve.Server/BulgeTool.cs:39`
**Rubric:** correctness
**Severity:** major
The rim slope `g` is the *steepest* windowed boundary flux over the rim. At a re-entrant corner, ∇u of −Δu = 1 is singular (u ~ r^(2/3)). The window is 2 × the mean length of the edges leaving the rim, so it shrinks as the mesh refines, and `g` grows with no bound. Measured with a scratch probe on an 8 × 8 grid of 0.25 m quads, the top-right 4 × 4 left out (an L), dome depth 0.1, tessellated at 0.125, 0.0625, 0.03125 and 0.015625:
- the reported rim angle is 28.19°, 32.76°, 38.55° and 44.78°;
- `rim_angle: 10` gives depths of 0.0334, 0.0278, 0.0225 and 0.0181: the same request gives 1.85× less depth on the finer mesh.

The convex 4 × 4 square under the same refinement reads 24.66°, 25.18°, 25.34° and 25.37°, which converges. A selection with a hole (20 × 20 grid, a 2 × 2 hole) reads 17.45° against 5.19° without the hole, because it is set by the hole's corners. The Reference tells agents "it does not change as the patch is tessellated finer". That holds only for convex outlines. The panel and disc tests are both convex, so nothing catches it. The person ruled on "the steepest over the rim" and on the estimator, but that definition has no finite continuous value here. This goes back to the person: either restrict the claim to convex outlines, refuse or warn on re-entrant rims, or measure something other than the maximum.
**Outcome:** fixed

Fix: by the person's ruling (2026-12-21), rim_angle is refused on an outline with an inward turn past 1 degree, a hole or a self-touching outline, naming depth instead; help says the angle holds on a convex outline; L and holed square refused, square, disc and panel accepted (1f2195d2)

### Two of the extra refusals and both warnings' numbers are not tested
**Where:** `tests/Carve.Core.Tests/BulgeTests.cs:260`, `:345`
**Rubric:** tests cover the Scope
**Severity:** minor
The person ruled on five extra refusals. `Refusals()` covers closed, normals-cancel and along-the-axis, but not "folds over itself across the axis" (no case at all; the finding above shows it is wrong in a way such a test would have caught). It also does not cover `rim_angle: cannot be read on ...` or the Core's undefined-`profile` refusal (`(BulgeProfile)7`). "Too thin" is reached only by the permissive `A_very_thin_patch_...` theory, which also passes if nothing is refused. The coarse-warning test checks only the strings "is coarse" and "tessellate it first, e.g. max_edge". It does not check the spec's numbers: the threshold (longest edge > 2R/4) and the suggested max_edge of 2R/10. A wrong factor in either would pass.
**Outcome:** fixed

Fix: the fold, cannot-be-read and undefined-profile refusals tested, and the coarse warning's 2R/4 threshold and 2R/10 max_edge checked on grids 2 to 6; 'too thin to solve' cannot be reached by any mesh PolygonMesh accepts, so its test now asserts what does happen, recorded in T-356's As built (1f2195d2)

### Smooth's "zero slope at the rim" is tested by a proxy
**Where:** `tests/Carve.Core.Tests/BulgeTests.cs:159`
**Rubric:** tests cover the Scope
**Severity:** minor
The spec asks for zero slope at the rim. The test asserts only that smooth's steepest rim-edge slope is under 25 % of the dome's, at a single tessellation. Its comment says the slope "falls as the mesh refines", but that is not checked. A profile such as `d·h²` (flat at the rim but not at the top), or one with a small nonzero rim slope, would pass. Checking that the steepest slope drops roughly with the edge length (0.01 against 0.0025), or comparing against d·(3û² − 2û³) at each vertex, would test the stated property.
**Outcome:** fixed

Fix: smooth checked at every vertex against d(3u^2-2u^3), and its rim slope shown to fall with each halving of the edge under a bound worked from the cubic (1f2195d2)

### `Bulge.Window` is a mutable static
**Where:** `src/Carve.Core/Bulge.cs:323`
**Rubric:** correctness
**Severity:** nit
`internal static double Window = 2;` is the estimator's window, which the person ruled on. Nothing writes it, but as a writable static it could be set by a test, under parallel xunit runs, and change every other bulge in the process. It should be `const`.
**Outcome:** fixed

Fix: Window is const (1f2195d2)

### Patch depth is reported rounded to 6 decimal places, not to significant digits
**Where:** `src/Carve.Server/BulgeTool.cs:117`
**Rubric:** correctness
**Severity:** nit
`Math.Round(x.Depth, 6)` keeps about 3 significant digits of a millimetre-scale depth that a `rim_angle` call solves for (for example 0.000123 m). A depth under 5e-7 m is reported as 0. An agent that replays the reported depth (as DishStage's rim_angle round trip does) gets up to 0.4 % of a key-top-sized dish back from the rounding alone. Round to significant digits (G6), as `axis` deserves too.
**Outcome:** fixed

Fix: depth and rim_angle reported to 6 significant digits; the axis, a unit vector, to 6 decimals with no negative zero, tested exact (1f2195d2, 466e5e76)

## Findings: the Cuts scenario stages, T-358, T-359 and T-393 (claude-opus-5-5)

### The break table's wrong solids carry the real mesh's cached face normals
**Where:** `scenarios/Carve.Scenario.Cuts/BulgeProbes.cs:90`
**Rubric:** correctness
**Severity:** major
`BulgePatch.Predicted` builds each wrong solid as `after with { Vertices = v }`. `Solid` is a record with a private cache, `_normals` (`CutsGeometry.cs:66`, filled by `FirstHit` at `:71`), and a record's `with` copies every instance field, so the cache comes along. Both stages call `BulgePatch.Checker` on `after` (`BulgeProbes.cs:379`, `solid.FirstHit`) before `Table` runs (`BulgeStage.cs:91` then `:96`; `DishStage.cs:84` then `:87`). By then `after._normals` holds the bulged normals. Every Flat or Sign row in both break tables is therefore ray-tested with flat (or flipped) vertices but the real bulge's normals. That affects back-face culling, the plane hit `t`, and the point passed to `Inside`, in `Silhouette`/`Boundary`, the visibility ray in `Wire`, and `SeenNarrow` in the dish's `Columns`. The error is worst in the grazing profile views, where a few degrees of normal moves the plane hit a long way along the ray. The breaks still read "caught", but the profile, wireframe and rim columns for those rows are measured on a hybrid solid, not on the prediction they name. `main` escapes only because it is copied before anything fills the cache, so the bug depends on call order. `Section.Cast` uses `solid.Normal(f)` fresh and is not affected.
**Outcome:** fixed

Fix: each wrong solid is built with its own normals; every row re-read (f25d80a3)

### New checks with no break or flat control shown failing
**Where:** `scenarios/Carve.Scenario.Cuts/CutsChecks.cs:181`
**Rubric:** tests cover the Scope
**Severity:** major
T-358's Notes require a break shown failing for every new check, and T-393's Scope asks for a flat-face control on every new check. Three checks have neither:
- `Contrast`. Nothing runs it against a flat or wrong frame. On the CRT its 94 comes from the orange side against the dark slab, so it would pass with flat glass.
- `BulgePatch.Checker`. Both stages pass it `after`, not the prediction (`BulgeStage.cs:91`, `DishStage.cs:84`). `CARVE_CUTS_BREAK` never reaches it, it has no column in either break table, and no wrong UV, mirror or flat prediction is shown failing it.
- `Section.Legible`. Its 8 px curve floor is never run on the Flat or Sign solid. The table runs only `Section.Check`.
**Outcome:** fixed

Fix: Contrast, Checker and Section.Legible each have a control shown failing in the break tables (f25d80a3)

### The CRT's glass is never colour-checked, and two CRT frames cannot tell flat glass from bulged
**Where:** `scenarios/Carve.Scenario.Cuts/BulgeStage.cs:131`
**Rubric:** correctness
**Severity:** minor
`Colours` returns null for face 1 and every glass piece (`_ => null`). In the shaded frame, `Look` therefore holds the glass, the subject of the stage, only to "not background". The shaded frame is also not in the break table. The CRT wireframe frame's Flat row is 0 in the last run's `bulge-breaks.md`. So of the CRT's six frames, only the profile (3 rows), the rim corner and the section can tell a flat glass from a bulged one. The code's own summary is honest ("the glass seen"). The gap against "every pixel worked from the geometry" is not recorded in T-358's `### As built`, whose frame notes say "the glass in the right colours".
**Outcome:** fixed

Fix: the glass is colour-checked within 2 under interpolated corner normals; the shaded frame cannot tell a 3 degree tilt (at most 1 level), so a seventh frame, bulge-crt-wire-close, catches flat (53) and sign (47) (f25d80a3)

### `bulge-rim-moved` moves a corner the rim frame cannot see
**Where:** `scenarios/Carve.Scenario.Cuts/BulgeProbes.cs:86`
**Rubric:** tests cover the Scope
**Severity:** minor
The break moves `Rim.Min()`. On the CRT that is box vertex 4, (-0.15, -0.1125, 0.01), the corner opposite the rim frame's target (0.14, 0.1, 0.011). The rim-corner column for that row is 0 in the last run, and only `Numbers` catches the break. The frame's stated point, "the rim where it was", has no break that moves a rim vertex it can see. On the key top, `Rim.Min()` is vertex 2, which happens to be the framed corner (caught, 1), so whether the frame is exercised is down to vertex numbering.
**Outcome:** fixed

Fix: the moved rim vertex is the one nearest the rim frame's target, caught there (CRT 5, key 1) (f25d80a3)

### `Section.Legible`'s luma step compares two constants, and the key's is against the wrong surface
**Where:** `scenarios/Carve.Scenario.Cuts/Section.cs:186`
**Rubric:** correctness
**Severity:** minor
`step = |Luma(CapColour()) - Luma(beyond)|` reads neither the frame nor the geometry, so it cannot fail on any run. For the key top, `beyond` is `Lit(Key, Vector3.UnitY, ...)`, a flat top (`DishStage.cs:251`). The pixels the scans actually cross just before the cap are the far half of the dish, whose triangles tilt toward +x by up to about 10°. So the reported "45 luma from the far top" is not the contrast at the edge the person looks at. `Check` does hold those pixels to their own colours, so the frame itself is sound; the legibility number is a proxy.
**Outcome:** fixed

Fix: the luma step is measured from the frame 4 px either side of the predicted edge, the least over the scans (CRT 161, key 42, floor 25), and flat and sign fail it (f25d80a3)

### The mirrored-camera control fails whether or not the mark is there
**Where:** `scenarios/Carve.Scenario.Cuts/BulgeStage.cs:150`
**Rubric:** design decision
**Severity:** minor
The control predicts the same solid from (-1, 0.5, 0.7), and from (0.5, 0.8, 1) on the key (`DishStage.cs:127`). Lit through `Lit(..., camera, p)`, the light also turns with that camera. A three-quarter view of an x-symmetric slab is not left-right symmetric on screen, so the mirrored prediction misses the frame even with no orange (or blue) side. The 428 and 173 failures do not show that the asymmetric mark is what separates the sides, which is what the failure message claims. The real check does catch a mirrored product, because face 5 is predicted orange. A control on a mirrored solid (as `BevelStage.Mirror` does), or on the same solid with the mark's colour swapped to the slab's, would show the mark's part. T-358's Scope asked for "a mirrored camera", so the spec may want revisiting rather than the code.
**Outcome:** fixed

Fix: by the person's ruling (2026-12-21), the mirrored-camera control is kept and a control with the mark predicted on the opposite side added; it fails (CRT 31, key 239) (f25d80a3)

### `CutsChecks.Lit` is a second copy of `ColourRule`'s specular
**Where:** `scenarios/Carve.Scenario.Cuts/CutsChecks.cs:66`
**Rubric:** design decision
**Severity:** nit
The per-point overload restates `ColourRule.Specular` and `ColourRule.Lit` line for line (GGX, Smith k, Schlick, `SkySpecular`, the diffuse and sky terms), changing only `v` to `Eye - point`. Checked against `ColourRule.cs:111-130` and `:179-185`, the maths is identical today. scenario-sky holds `ColourRule` to the measured sky, but nothing holds this copy, so a refit of `ColourRule` would leave the Cuts and Bulge prediction behind silently. An eye-vector parameter on `ColourRule.Lit` would keep one copy.
**Outcome:** fixed

Fix: ColourRule gained toEye overloads that delegate by default, and CutsChecks.Lit calls them, so there is one copy of the maths (f25d80a3)

### `CARVE_CUTS_BREAK` is parsed in three places, and its doc names only the bevel breaks
**Where:** `scenarios/Carve.Scenario.Cuts/CutsChecks.cs:19`
**Rubric:** correctness
**Severity:** nit
`CutsChecks.Break`'s summary lists `bevel-mirror` and `bevel-soft` only. `BulgePatch.Selected` and `SelectedDish` (`BulgeProbes.cs:34`, `:43`) read the same variable again with their own switches. The names do not clash (bevel-*, bulge-*, dish-*). But the variable's one documented home omits five of its seven values, and a misspelt name silently means "no break".
**Outcome:** fixed

Fix: CARVE_CUTS_BREAK is read once in CutsChecks.Break, every name documented, an unknown name fails the run (f25d80a3)

## Findings: the whole diff (claude-opus-5-5)

### CLAUDE.md's Cuts row names the wrong file for the shared helpers after the refactor
**Where:** `CLAUDE.md:95`
**Rubric:** correctness
**Severity:** minor
The row says the bulge stages' shared helpers are "(`BulgePatch`, `Wire` and the contrast and `Noted` controls) in `BulgeProbes.cs` and `CutsChecks.cs` (`Plane` and `Checker`, and `Look` taking the hit point for the key top)". In the code it is the other way round. `Plane` and `Checker` are members of `BulgePatch` in `BulgeProbes.cs` (`BulgeProbes.cs:334`, `:348`; called as `BulgePatch.Plane` and `BulgePatch.Checker` in `BulgeStage.cs:144`/`:200` and `DishStage.cs:122`/`:217`). `Contrast`, `ContrastFloor`, `Noted`, `ThreeQuarters` (moved out of `TessellateStage`) and the per-point `Lit` are in `CutsChecks.cs` (`:66`, `:172-216`). Commit 203a5995 edited this sentence (it dropped the `corners` flag) but did not correct the file attribution. The row also does not mention the helpers that commit added to `BulgePatch` (`CompareSample`, `SameVertices`, `BoxFaces`, `RimDrop`). This matters because four other scenarios link `CutsChecks.cs` (Shapes, Stairs, Room, Gatehouse), so a reader needs to know which shared file holds what.
**Outcome:** fixed

Fix: the Cuts row names where each helper lives (f25d80a3)

### The tool description says each patch gets "its own depth", against the ruling and the code
**Where:** `src/Carve.Server/BulgeTool.cs:18`
**Rubric:** correctness
**Severity:** minor
The description says: "Each connected patch is bulged on its own, with its own axis and its own depth." The milestone's ruling (*Decided at planning*: "Several patches in one selection are each solved on their own, **with the same depth**") and `Bulge.cs:281-291` both give every patch the requested `depth` when `depth` is given. Only a `rim_angle` call solves a different depth per patch. An agent reading "its own depth" could think a depth call is rescaled per patch. `help`'s Reference does not correct this. Suggested wording: "with its own axis, and the same depth (or, for rim_angle, the depth that angle gives it)".
**Outcome:** fixed

Fix: the description says the same depth on every patch with depth, each its own with rim_angle (1f2195d2)

### `help {"tool":"bulge"}` claims "every error" but leaves two out
**Where:** `src/Carve.Server/BulgeTool.cs:43`
**Rubric:** correctness
**Severity:** nit
The Reference's list of errors is introduced as every error, but it omits two refusals `Bulge.Apply` makes:
- an empty `faces` (`Bulge.cs:81`, "faces is empty: nothing to bulge"), which an agent can send as `"faces":[]` or as a `{"where":...}` query that matches nothing;
- a `rim_angle` that cannot be read because the patch's rim has no edge to leave by (`Bulge.cs:286`, "give depth").
`HelpToolTests` measures the length only, so nothing catches the gap.
**Outcome:** fixed

Fix: help names empty faces, rim_angle with no rim edge, and the non-convex refusal, and a test checks it names every error (1f2195d2)

### The changelog describes T-393 by its candidate remedies, not by what was built, and T-358/T-359 say five frames
**Where:** `docs/changelog/UNRELEASED.md:5-7`
**Rubric:** correctness
**Severity:** minor
The T-393 line reads "by a glossy highlight, a normals frame or a clearer profile". That is the task's title, a list of options. What was built, and what the person approved, is a section frame: `plane_cut` through x = 0, seen edge-on, then `undo` (`Section.cs`, the Retrospective's *Not as planned*). The glossy and normals routes were measured and rejected. The T-358 and T-359 lines each say "shows it in five frames". After T-393 each stage ends with a sixth frame, as the Retrospective says ("six frames"). The changelog is the user-facing record, so it should say what shipped.
**Outcome:** fixed

Fix: T-393 described by the section frame, T-358 seven frames and T-359 six (1f2195d2, and this commit)

### `CutsChecks.cs` is shared with four other scenarios, but no member's Verify covers them; the rebase and refactor postdate the recorded verify
**Where:** `scenarios/Carve.Scenario.Cuts/CutsChecks.cs:66-216`; `tests.json` (suites `scenario-shapes`, `scenario-stairs`, `scenario-room`, `scenario-gatehouse`)
**Rubric:** verify scope
**Severity:** minor
T-358, T-393 and the refactor commit 203a5995 changed `CutsChecks.cs`:
- the `Look` overload now works out a hit point by `camera.Ray` and a plane intersection for every probe;
- `Lit` per point, `ThreeQuarters`, `Contrast` and `Noted` were added.

The Shapes, Stairs, Room and Gatehouse scenarios link this file (I built all four; they compile clean). Their suites list it as an input, but T-358, T-359 and T-393 each declare `**Verify:** scenario-cuts` only. T-356 changed `Displace.cs`'s `Border` (pin_border) under `core-unit` alone; the `server-unit` and `scenario-cuts` pin_border paths are covered only by the milestone run.

The Retrospective records `cairn milestone M-45 verify` at fa64ab27. That is before commit 7359fe49 (the `MeshEditor` port) and commit 203a5995 (the refactor), and I found no record of a run after them. Before finish, a fresh milestone verify should run at least `core-unit`, `server-unit`, `scenario-cuts`, `scenario-replay` and the four suites that link `CutsChecks.cs`.
**Outcome:** fixed

Fix: the final milestone verify before finish re-runs every suite whose inputs moved, the four scenarios that link CutsChecks.cs among them, and ColourRule's linkers too

### T-357's As built gives a tool count that the rebase made stale
**Where:** `docs/tasks/T-357-the-bulge-tool.md:124`
**Rubric:** correctness
**Severity:** nit
The As built says "Pins moved: tool count 60 to 61 (`ToolHarnessTests`)". After the rebase the pin is 68 to 69 (`tests/Carve.Server.Tests/ToolHarnessTests.cs:30`). It was true when written, but the As built no longer matches the diff that lands. A one-line note that the rebase moved it would fix this.
**Outcome:** fixed

Fix: T-357's As built gives the count after the rebase, 68 to 69 (1f2195d2)

## Summary

Three reviewers ran in parallel, each on Opus 5.5, the strongest model among M-45's implementers. Two read their
parts whole: the Core edit and the `bulge` tool (`Bulge.cs`, `SparseSolver.cs`, `BulgeTool.cs` and their tests),
and the Cuts scenario stages (T-358, T-359, T-393). One read across the whole diff: the interfaces between members,
the rebase onto main, the docs, `tests.json`, the changelog and scope. The split follows the risk: a numerical solver
and a new public tool on one side, scenario checks whose power to fail is the point on the other.

20 findings: 4 major, 10 minor, 6 nits. None is a blocker.
