---
description: >-
  Review of M-14, round 3: the fixes for RV-179
---
# RV-181 — Review of M-14, round 3: the fixes for RV-179

**Status:** Answered

**Reviews:** M-14

**Round:** 3

**Previous:** RV-179

**Diff:** 912f84073594593cbec6b5314f180ec731ebf980 against b49c7881

**Criteria:** 6ecf49458821bdda395069ad0b1376b469210c20 (with D-1, D-2, D-5, D-6, D-8)

**Reviewer:** one reviewer, claude-opus-5-5: the fixes for RV-179

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD` with
     the tracker's docs/ left out (reviews.diff_patch_id computes it). Criteria: filled at reserve,
     a fingerprint of the reviewed item's acceptance criteria and the design decisions they cite;
     leave it as it is. Reviewer: the model or agent that reviewed. The reviewer writes one ### per
     finding under ## Findings, saying what was found and where, with an **Outcome:** line left as
     —; the implementer fills each with `fixed`, `skipped: <reason>`, `no change needed: <reason>`
     or `deferred to <ID> (owner: <who>): <reason>`, then sets **Status:** Answered. Several
     reviewers in one round write into this one file, each under its own `## Findings: <its part>`
     heading in place of ## Findings; every ### under any of them is a finding. See the cairn
     skill's references/artifacts.md and orchestration.md. -->

## Findings: the fixes for RV-179 (claude-opus-5-5)

All nine of RV-179's fixed findings hold as written, with one exception: the solidify fix, which holds for the case it was given but not for the claim made in the text. Checked in unpacked copies of `d1977b2c` and of `a93e7410^`. The M-shaped prism now names 0.4721 (notch at 1) and 0.1297 (notch at 0.3). Each named value is accepted, 1.001 times it is refused on faces 0 and 1, and the first thickness refused in a scan is 0.473 and 0.130. Random 4 x 4 sheets with heights to 0.02 (300 cases at offset -1) and to 0.2 or 0.3 (offsets -1, 0, 1 and 0.5) give no named value refused, none under the real limit, and no thinner wall refused. `SolidifyTests` and `BevelTests` pass (118), and so does `BevelToolTests` (41), including the new end-edge text theory. The end-edge sentence, the turn / segments rule and the two guide lists are back, and they read as the tool behaves. In B-46, `CLAUDE.md`, B-37, B-38, the retrospective, RV-175 and `FinishJudge.Allowed` now agree with the code on 4 / 4 (`#4B5320`) / 2 / 3 (`#5E8A3A`) and on which frames carry the floor of 25. The new crate viewer check passes on a copy of the last finish run (`CARVE_FINISH_RUN`, 3 passed). The order it works out from `view.json`'s `toSun` (0.284, 0.805, 0.521) is top, then +Z, then +X. That run's frames read 228 / 218 / 213 (`viewer-front`) and 226 / 218 / 212 (`viewer-angle`). Only the crate's view is ordered; the rover has no order check, and no claim says it has. `RoundsStage`'s strip-to-patch check is in the code as described. I did not rerun its break, because scenarios need the GPU and the verify was running. What does not hold is new code from the solidify fix. Its search for a thickness that builds assumes that a thinner wall builds wherever a thicker one does, and that is false.

### Solidify's halving assumes a thinner wall always builds, and on a steep sheet it names 0 or 1.1e-7 while 0.2034 builds

`src/Carve.Core/MeshSolidify.cs:139-146` (`Largest`) and the help at `src/Carve.Server/SolidifyTool.cs:51` ("{x} is one solidify has built ... found by halving, so it surely fits"). Minor (no bad mesh gets out, but the agent is told something false); rubric 1. `Largest` caps the search at the requested thickness, then bisects from 0 on "the build succeeds". That works only if success is monotone in the thickness. On non-flat quads it is not. A rim `[a, a', b', b]` is a skew quad, and at small thicknesses the face check can see it as crossing itself where at larger ones it does not. A second-shell copy can also cross itself in a narrow window below a thickness that builds.

Confirmed by a run. The mesh is a 4 x 4 quad sheet over the unit square, vertex (i/4, j/4, h[5j+i]), with h = -0.100402474, -0.3173388, 0.113323905, -0.19670539, 0.3438097, -0.2998695, 0.17081821, -0.0822592, -0.3289518, 0.0914677, -0.25723547, -0.2532018, -0.27918765, 0.39063543, -0.29516938, -0.35064682, -0.23335019, -0.27710232, 0.3118812, 0.3215538, 0.0030899728, 0.39872035, 0.34530732, -0.19040605, 0.3154193. It is solidified at offset 0:
- At 5, the answer is "the largest thickness that fits is 0.2034", and 0.2034 builds.
- At 0.2, 0.19, 0.1, 0.05 and 0.01, the answer is "the largest thickness that fits is 1.136E-07" (rims faces[46] and faces[39] "self-intersecting").
- At 0.001, the answer is "the largest thickness that fits is 0". The search never found a build, and `fits > 0 &&` lets an unbuilt 0 through.

So three calls on one mesh give three different "largest" values, two of them false. The same happens at offset -1: random 4 x 4 sheets with heights to 0.4 gave 4 of 150 such cases (seed 5). In one of them the named 0.234 builds, a scan finds 0.168 refused on the second shell's copy of face 8, and every other 1/20 step from 0.0117 up builds. On the old code each of these calls gave Commit's own refusal and named no thickness, so the false figure is new. The build's refusal at small thicknesses was there before. Not confirmed: the last loop (`fits * 0.999` until a build succeeds) has no limit on the number of builds when `RoundDown(lo)` and everything under it fails.

Fix: search down from the solve's value, not up from 0, and do not cap the search at the requested thickness. For example, step down by a fixed factor, at most a dozen or so builds, and take the first one that builds. Where nothing is found, say so ("no thickness up to {x} was found to build") rather than naming 0. Soften the help to "a thickness solidify has built", dropping "the largest". Add the sheet above as a test: the value named at 0.001 and at 5 builds, and is never 0.

**Outcome:** fixed

Fix: B-48. The solved value is built once and named only if it builds; no halving and no loop. A test on the steep sheet holds it at every thickness asked.

### On a dense mesh, one refused solidify now runs a dozen full builds: 13 s where the old code took 0.36 s

`src/Carve.Core/MeshSolidify.cs:139-146` and `:154`. Minor; rubric 1 (a tool call that holds the model for this long reads as a hang). An accepted solidify costs what it did. Every refusal now builds the whole result at least once more, and where the solve overshoots it builds up to 40 more times in the bisection, plus the 0.999 loop.

Confirmed by a run, old code (`a93e7410^`) against new, in Release, with the time measured after a warm-up call:
- A smooth 200 x 200 quad sheet (40,000 quads, heights 0.05 sin cos): accepted at 0.01, 2.1 s old and 2.0 s new. Refused at 5, 0.73 s old and 2.2 s new.
- The same sheet with one steep 40 x 40 corner of random heights, at the same 0.25 spacing: refused at 5, 0.36 s old and 13.2 s new. The new code names 7.638E-06; the old named 0.01843.

The far-side solve itself is cheap on quads. A flat 4,000-gon takes 3.8 s against 0.8 s, which matters only for very large n-gons. This is not the round-2 reviewer's mesh, which I did not have, but a sheet of the same face count.

Fix: limit the builds, as in the finding above. Also skip the check build where the solve is exact by the help's own rule: every corner on at most three planes, and every face flat to the planarity limit.

**Outcome:** fixed

Fix: B-48. The steep case falls from 14.1 s to 0.8 s. A refusal on a 40,000-quad sheet still costs one check build, about 1.5 s against 0.4 s before M-14; accepted calls are unchanged. A skip for exact solves was not taken, because the build also checks the rims, which the solve does not cover. Recorded as known in the retrospective.

### The `#5E8A3A` tolerance is still in force on a ruling made from the wrong figure, and nothing records that the right one was put to the person

`docs/milestones/M-14-bevel-and-finish.md:184`, `scenarios/Carve.Scenario.Finish/FinishJudge.cs:93` and `:100`, `CLAUDE.md:99` and B-46's Fix. Minor; rubric 7, and RV-179's own fix ("put '4 of 1096, worst 3' to the person ... Record the ruling"). B-46 corrected the records to say that the person approved 3 levels from "4 of 15594 pixels" and was told the wrong denominator. Every record stops there: no later ruling on the right figure (4 of 1096, 14 times as common), no date, no "confirmed". `Allowed` still grants 3. As written, RV-179's outcome "fixed" covers the bookkeeping but not the ask. Confirmed by reading (`git grep` over `d1977b2c`). Fix: put 4 of 1096, worst 3, to the person. Record the answer, with its date, in the retrospective, `FinishJudge`'s comment and the `CLAUDE.md` row. If the person declines, hold `#5E8A3A` to 2.

**Outcome:** fixed

Fix: B-48 records the person's second ruling of 2026-12-21: on the true figure, 4 of 1,096 pixels, the 3 levels stand.

## Summary

3 Minor findings. 8 of RV-179's 9 fixes hold; the solidify one holds where it was aimed and makes new false claims elsewhere.
