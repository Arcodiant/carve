---
description: >-
  Second re-review of M-45
---
# RV-186 — Second re-review of M-45

**Status:** Answered

**Reviews:** M-45

**Round:** 3

**Previous:** RV-184

**Diff:** 6a5e2ab0bd01c23efd29393b57be99c942697a54 against origin/main

**Reviewer:** claude-opus-5-5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### No test pins the size of the float-grid allowance
**Where:** `tests/Carve.Core.Tests/BulgeTests.cs:568` (`The_disc_is_held_far_from_the_origin_and_an_L_is_still_refused`); `src/Carve.Core/Bulge.cs:350-351` (`GridSpacing`), `:389-399`
**Rubric:** tests cover the Scope
**Severity:** nit
The new test checks only the two ends of the rule: the far disc is accepted (which any allowance at least as large as the noise gives) and the far L, a 90 degree corner on 0.25 m edges, is refused. At 1000 m that L's allowance is 2 x 6.1e-5 / 0.25 = 0.03 degrees, so the 1 degree floor decides it, and the near-origin 0.5 and 2 degree tests sit far under the grid term too. `GridSpacing` could return a spacing about a thousand times too large, or the factor 2 could be 200, and every test would still pass; only a too-small allowance is caught. A case where the grid term decides, such as a fine outline far out with an inward turn somewhat above 2 s over its shorter edge (refused) and the same outline with a turn just under it (held), would pin the person's ruling as written.
**Outcome:** fixed

Fix: The_float_grid_allowance_is_2_s_over_the_shorter_edge pins it: the far disc is accepted only by the grid term (allowance past 1.5 degrees), and a 6 degree inward corner on 0.5 mm cells at 100 m, where the allowance lies between 1.5 and 3 degrees, is still refused (9af5272c)

### Two comments describe the rule and the new test wrongly
**Where:** `src/Carve.Core/Bulge.cs:355-356` (`Reentrant`'s summary); `tests/Carve.Core.Tests/BulgeTests.cs:527-528`
**Rubric:** tracker hygiene
**Severity:** nit
- `Reentrant`'s summary still says a patch is held when there is "no turn inward ... past `ReentrantTurn`". Since 27f6561e the limit is the larger of `ReentrantTurn` and 2 s over the shorter edge (`GridSpacing`'s own summary says so).
- The self-touching test's summary says "A 3 x 3 grid with the middle cell and the far corner cell left out". The code is `GridWithout(5, ...)` leaving out cells (2,2) and (3,3), the middle cell and its diagonal neighbour, which meet the middle cell's hole at one vertex. RV-184's Fix line describes it correctly.
**Outcome:** fixed

Fix: Reentrant's summary states the whole rule, and the self-touching test's summary describes the 5 x 5 grid with cells (2,2) and (3,3) left out (9af5272c)

## Summary

Round 3 of M-45's review, read at 2e84bf4b against `origin/main`. Read: RV-184 with its answers; the fix commits b5ae6fe8 and 27f6561e whole; `Bulge.Reentrant` and `GridSpacing`, the test helpers (`Disc`, `GridWithout`, `Run`), the bulge help, CLAUDE.md's Cuts row, `BulgeStage`'s summary and the T-356, T-357 and T-358 changes. Run: the Core Bulge tests (54 pass), and a scratch probe of `Bulge.Apply` under `$env:TEMP` (Release): the test's 9 mm, 256-sided disc tessellated at 1 mm, under four orientations (untilted, tilted 30 degrees about x, axis along (1,1,1), and an arbitrary yaw/pitch/roll), shifted by (D,0,D), (D,D,D) and (-D,0.3D,0), with D on 61 log steps from 10 m to 10 km, `rim_angle` 10. No run was refused as re-entrant, touching or holed, and every held run read 10 degrees within 0.01. From about 2.2 km some runs are refused as folding, because the float grid there turns 0.2 mm triangles over. That is a separate, real limit and outside this fix. 256 sides is the most `Primitives.Cylinder` allows, so this is the finest round rim the tools build.

How RV-184's four answers held:
- **The 1 degree rule far from the origin (minor): holds.** `GridSpacing` is `MathF.BitIncrement((float)c) - (float)c` at the largest absolute coordinate over the outline's vertices (x, y and z of the stored 3D positions, not the projected ones). That is the float spacing every outline coordinate is at or under. At 0 it gives the smallest subnormal, about 1.4e-45. An empty outline cannot reach it, because `rim.Count == 0` is refused before the solve, and `DefaultIfEmpty(0)` covers it anyway. A zero-length edge gives no grid term (`shorter > 0`). Near the origin the term is negligible: a 1 m coordinate on 1 mm edges gives 0.014 degrees, so the limit is exactly 1 degree there, and the 0.5 and 2 degree tests are unchanged. The new test fails without the fix: the old rule refused this disc at 100 m (1.62 degrees, RV-184's probe), and the test asserts it is held at 100 m and 1000 m. The far L is still refused. The 1 degree floor, the hole and touching checks and the solve are unchanged, so no check was loosened beyond the ruling. The help and T-356 state the cost. 2 s is not a strict worst case for three points each off by up to about 0.87 s, but the probe found no false refusal in practice. See the first finding for what the test does not pin.
- **The self-touching refusal untested (minor): holds.** In `GridWithout(5, (2,2) or (3,3))` the two missing cells share the corner vertex (3,3), and every other cell is still edge-connected, so this is one patch. Its inner boundary passes through that vertex twice, giving two boundary half-edges out of it and two into it. `next.TryAdd` or `into.TryAdd` fails there before the loop count is reached, and only those returns produce "touches itself at vertices[". Removing them would end in "has a hole", and making them return null would let the solve succeed. Either way the test fails. The third return, a vertex with an edge out but none in, cannot fire on a mesh of consistently wound triangles, and no test reaches it. That is acceptable as a defence.
- **The seventh frame (minor): holds.** T-358 records the person's approval in the Waystone review of 2026-12-21. CLAUDE.md's Cuts row says "seven frames" and names `bulge-crt-wire-close`, and its section is "the CRT's seventh". `BulgeStage`'s summary says "Seven frames" and names all seven, which match the seven `bulge-crt-*` names in the stage. T-358 has one `## Notes` and one `### As built` and records the frame. T-357's As built gives 6 significant digits for depth and rim_angle and 6 decimals for the axis.
- **Per-point `Lit` clamping (nit): holds.** Each linear channel is clamped to 0..1 before `Srgb`, as `ColourRule.Encode` does. The change only affects the bulge and dish stages, and it makes their predictions the same as before RV-180's change.

The scenarios were not run. Their only code change is the clamp, which restores the earlier output. The final milestone verify that RV-184 asked for still stands.

New: 2 findings, both nits. None is a blocker.
