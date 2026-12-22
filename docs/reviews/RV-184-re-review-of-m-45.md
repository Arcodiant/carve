---
description: >-
  Re-review of M-45
---
# RV-184 — Re-review of M-45

**Status:** Answered

**Reviews:** M-45

**Round:** 2

**Previous:** RV-180

**Diff:** 246cd029f145f190c99fe32327894c94fbc2a028 against origin/main

**Reviewer:** claude-opus-5-5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings

### The 1 degree inward-turn rule refuses `rim_angle` on a convex outline that sits far from the origin
**Where:** `src/Carve.Core/Bulge.cs:341` (`ReentrantTurn`), `:384`; the claim in `docs/tasks/T-356-bulge-in-the-core-a-membrane-shape-over-a-selection-with-its-rim-fixed.md:229`
**Rubric:** correctness
**Severity:** minor
The rule takes an absolute 1 degree as the line between float noise and a real corner, and T-356's As built says "a tessellated straight edge turns only by float noise". That holds only near the origin. Vertices are floats, so a vertex `D` metres from the origin sits on a grid of about `D * 6e-8`, and on a fine rim with edges of length `l` that noise turns the outline by about `D * 6e-8 / l` radians. A scratch probe (Release, `Bulge.Apply` directly, under `$env:TEMP`): the test file's disc (radius 9 mm, 256 sides, cap tessellated at 1 mm, `rim_angle` 10), moved to `(D, 0, D)`:
- `D` = 0 and 10: held, 10 degrees;
- `D` = 100: refused, "its outline turns inward by 1.62 degrees at vertices[281] (a re-entrant corner) ... give depth";
- `D` = 300 and 1000: refused at 8.13 and 14 degrees.

The panel (0.01 edges) is held at 1000 m, so the limit depends on the edge length against the distance. A key-sized disc in a scene placed 100 m out is not unusual, and the error tells the agent its round outline has a re-entrant corner. The noise is in the stored float positions, so projecting relative to the patch's centre would not remove it. The threshold would have to allow for the float spacing at the outline's coordinates over its edge lengths, or a turn would have to be measured over a span of rim rather than at one vertex. No test places a patch away from the origin.
**Outcome:** fixed

Fix: by the person's ruling (2026-12-21), a turn counts as inward only past the larger of 1 degree and 2 x the float grid spacing at the outline over the shorter edge (GridSpacing beside ReentrantTurn); the 9 mm disc at 100 m and 1000 m is accepted and an L there still refused; help says a small inward corner far from the origin may go unread (27f6561e)

### The self-touching outline refusal has no test
**Where:** `src/Carve.Core/Bulge.cs:364-368`; `tests/Carve.Core.Tests/BulgeTests.cs` (`NonConvex()` is `["L", "hole"]`)
**Rubric:** tests cover the Scope
**Severity:** minor
The person's ruling refuses `rim_angle` on a hole, a self-touching outline, or an inward turn past 1 degree. The L, the holed square and the 0.5 and 2 degree turns are tested. No test builds an outline that touches itself at a vertex (for example a ring of faces whose hole meets the outer edge at one vertex), so the three `touches itself` returns could be deleted, or return null, with every test still passing. `Help_names_every_error` checks only that help's text contains the words "touches itself".
**Outcome:** fixed

Fix: a 5 x 5 grid with cells (2,2) and (3,3) left out gives one patch whose outline passes through a vertex twice; rim_angle refused naming it, depth still works (b5ae6fe8)

### The seventh frame `bulge-crt-wire-close` was added without the person's agreement, and the docs still say five frames
**Where:** `scenarios/Carve.Scenario.Cuts/BulgeStage.cs:258` (the frame), `:18` ("Five frames"); `CLAUDE.md:95`; `docs/tasks/T-358-the-bulged-crt-face-in-the-cuts-scenario.md:78-148`
**Rubric:** design decision; tracker hygiene
**Severity:** minor
T-358's Notes say "Ask, don't land. A tolerance, a probe's target, or a frame the sketch did not agree goes back to the person." The sketch agreed five frames (T-393 added the section, which the person approved in Waystone). The close wireframe is a new frame. Its direction (1, 1.15, 0.68), zoom 6 and target (0.005, 0.002, 0.012) were "found by trying". Moving a camera to keep lattice edges inside the allowance is what the earlier ruling allows ("the camera moved, no rule loosened", T-358 and T-359), and the frame's power to fail is shown (flat 53, sign 47, at least 100 lattice edges, the rule unchanged). So the frame is a legitimate camera choice, not a loosened check. But no record shows the person agreed to it, or that anyone looked at it, and nothing records it as built:
- `CLAUDE.md`'s Cuts row, which f25d80a3 edited, still says the CRT is "seen in five frames (...)", does not name the close wireframe, and then says "Both stages end with a sixth frame". The changelog now says seven.
- `BulgeStage`'s summary still says "Five frames".
- T-358's `### As built` does not mention the seventh frame, the glass colour check under interpolated normals, or the new controls. The file also holds two copies of `## Notes` and `### As built` (from f865e4eb). The second copy is stale: it still has "Sample compare (OPEN, goes to the person)", although the first copy and B-39 settle it.
- T-357's As built (`:156`) says `patches` reports the axis "to 6 significant digits"; 466e5e76 changed it to 6 decimals.
**Outcome:** fixed

Fix: the person approved bulge-crt-wire-close in a Waystone review (2026-12-21); CLAUDE.md's Cuts row and BulgeStage's summary name all seven CRT frames, T-358's duplicate stale sections removed and its As built records the frame, T-357's As built gives the reporting precision (b5ae6fe8, 27f6561e)

### `CutsChecks.Lit` per point no longer clamps, so it is not quite the code it replaced
**Where:** `scenarios/Carve.Scenario.Cuts/CutsChecks.cs:72-77`
**Rubric:** correctness
**Severity:** nit
The removed copy encoded each channel with `ColourRule.Encode`, which clamps linear light to 0..1. The new body calls `Shed.Checks.Srgb`, which does not clamp. Where a highlight saturates a channel, the prediction now reads above 255 while the frame holds 255. This is stricter, not looser, and the per-point overload is called only by the bulge and dish stages, which pass. But the commit describes it as removing a copy of the maths, and it also changed the output range. `ColourRule`'s new `toEye` overloads themselves are exact: each old signature passes `direction` as `toEye`, which gives the same `v` in `Specular` and the same argument to `SkySpecular` as before. So no other scenario's numbers move.
**Outcome:** fixed

Fix: the per-point Lit clamps each linear channel to 0..1 before sRGB, as ColourRule.Encode does (b5ae6fe8)

## Summary

Round 2 of M-45's review, read at 8e223d75 against `origin/main`. Read: RV-180 with its answers; the fix commits 1f2195d2, f25d80a3 and 466e5e76 whole; the current `Bulge.cs` solve path, `BulgeTool.cs`, the bulge and dish stages, `BulgeProbes.cs`, `Section.cs`, `CutsChecks.cs`, `ColourRule.cs` and the tests. Run: the Core and server Bulge and help tests (51 and 38 pass), and one scratch probe of `Bulge.Apply`. The scenarios were not run.

How RV-180's 20 answers held:
- **Fold is a mix of orientations (major): holds.** `cw > 0 && ccw > 0` alone refuses. An all-clockwise patch is mirrored by swapping x and y, which keeps every length and angle, so the membrane and `Steepest` are unchanged. The offset is along the axis as given, so `[0,-1,0]` with +d equals `[0,1,0]` with -d. Tests cover depth, rim_angle and two opposite patches. The probe holds the panel under -Y, +Y and a tilted axis at 10 degrees.
- **rim_angle on non-convex outlines (major): holds, by the person's ruling.** Boundary half-edges come from the counter-clockwise triangles, so the outer loop runs counter-clockwise with the patch on its left. An inward turn is then a negative signed turn, and holes and pinches are caught by the loop and degree counts. The L, the hole and the 0.5 and 2 degree turns are tested. See the first two findings: a false refusal far from the origin, and the untested pinch.
- **Untested refusals and warning numbers (minor): holds.** Fold, cannot-be-read and undefined profile are tested, and the coarse warning's 2R/4 and 2R/10 are checked on grids 2 to 6.
- **Smooth's rim slope (minor): holds.** Each vertex is checked against d(3u^2-2u^3), and the rim slope is shown falling at each halving of the edge.
- **Window mutable (nit): holds.** It is `const`.
- **Depth digits (nit): holds.** Depth and rim_angle use G6. The axis rounds to 6 decimals, and `+ 0.0` removes negative zero. Tests cover 0.000123457, -4.2e-7 and the exact axis.
- **Cached normals in wrong solids (major): holds.** `Predicted` builds `new Solid(v, after.Faces)`. `Solid` has no other fields, and no other `with { Vertices` remains.
- **Controls for Contrast, Checker, Legible (major): holds.** Each control fails on one flat face, on mirrored UVs (`0.5 - u` inside the left-half layout), or on the flat and sign solids. Each logs a note when it does not fail, and has a table column.
- **CRT glass colour (minor): holds.** The corner normals are angle-weighted over the glass, as `Shading` works them, interpolated by the hit point's barycentric coordinates, held within 2. The shaded frame's weakness against a flat glass is stated, and the close wireframe catches it (see the third finding for the frame's standing).
- **Rim-moved vertex (minor): holds.** It is the rim vertex nearest the rim frame's target, and a note is logged if the rim frame misses it.
- **Section.Legible step (minor): holds.** The step is read from the frame 4 px either side of the predicted edge, as the least over the scans, floor 25 unchanged.
- **Mirrored-camera control (minor): holds, by the person's ruling.** The mark is swapped to the -x (CRT) and +z (key) side. The seen mark face is then predicted in the slab colour, so the failure comes from the mark.
- **Copy of the specular (nit): holds,** apart from the clamping nit above. The defaults leave every other `ColourRule` caller unchanged.
- **CARVE_CUTS_BREAK (nit): holds.** It is read once in `CutsChecks.Break`, every name is documented, and an unknown name logs a note at the run's start.
- **CLAUDE.md helper attribution (minor): holds for the helpers.** The row's frame count is now wrong (third finding).
- **"Its own depth" (minor), help's missing errors (nit), changelog (minor), T-357's tool count (nit): hold.** `Help_names_every_error` checks five fixed phrases. It would not catch a future refusal that help leaves out.
- **Verify scope (minor): holds as a commitment, not yet done.** The last recorded milestone verify is at fa64ab27. The final verify before finish must still run the four `CutsChecks.cs` scenarios and every suite that lists `ColourRule.cs` as an input.

Checks not loosened: the colour limit of 2, the 25-luma floor, the wireframe rule with the 3/4 allowance on lattice edges only (`Wire` untouched by the fixes), the 8 px curve floor and the exact axis check are all as they were. No tolerance in the Core tests was widened.

New: 4 findings, 3 minor and 1 nit. None is a blocker.
