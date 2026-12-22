---
description: >-
  Review of M-14, round 4: B-48
---
# RV-182 — Review of M-14, round 4: B-48

**Status:** Answered

**Reviews:** M-14

**Round:** 4

**Previous:** RV-181

**Diff:** d109dcdc78e3528409b26e3b03f63164bfc72cb4 against b49c7881

**Criteria:** 6ecf49458821bdda395069ad0b1376b469210c20 (with D-1, D-2, D-5, D-6, D-8)

**Reviewer:** one reviewer, claude-opus-5-5: B-48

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

## Findings: B-48 (claude-opus-5-5)

All three of RV-181's findings are fixed as answered. I checked them in a Release harness against unpacked copies of `1aba8e46` (B-48) and `a93e7410` (B-45). (1) No refusal names a thickness that does not build, and none names 0. This holds on RV-181's steep sheet at offsets 0, -1 and 1, with 5, 1, 0.3, 0.2035, 0.2, 0.19, 0.1, 0.05, 0.01, 0.001 and 0.0001 asked, and on every other mesh I tried. B-45 named 0 (never built) at 0.001 / offset 0, and at most thicknesses at offset 1. By construction a named value is one `Build` has just accepted, and `Solidify` at that value takes the same path. The M-shaped prism still names 0.4721 (notch at 1) and 0.1297 (notch at 0.3), at 0.7, 5, 0.48 and 0.4722 asked, and each named value builds. (2) `Fits()` memoises one `Build`, so a refusal costs at most one extra build and there is no loop left. On the small meshes every refusal took 1 to 4 ms where B-45 took 16 to 60 ms. I did not rerun the 40,000-quad timing. (3) The second ruling on `#5E8A3A` (4 of 1,096, 3 stands, dated 2026-12-21) is in `FinishJudge.Allowed`'s comment, the M-14 retrospective, `CLAUDE.md`'s scenario-finish row and B-46's Fix. `Allowed` is unchanged. The help and the one server test (`SolidifyToolTests`, which matches only "folds the wall here") agree with the new wording. No guide page quotes the refusal. The old form survives only in T-313's historical spec. The two findings below are both in the new naming rule.

### On gentle, slightly curved sheets the refusal now names no thickness where B-45 named the true limit (14 of 100 random cases)

`src/Carve.Core/MeshSolidify.cs:137-141`. Minor; rubric 1. Where a face is not flat, the solve overshoots the real fold by a fraction of a percent. The one build at the solved value then fails, and the refusal names nothing, even though success is monotone on these meshes and B-45's search found the real limit. Confirmed by a run. I made 100 random 9 x 9 quad sheets over the unit square with heights uniform in +-0.02 (`new Random(3)`) and solidified each at 5, offset -1. B-45 names a value on all 100, and each named value builds. B-48 names none on 14 of them. On three of those I scanned the thickness from 0.001 to 0.4 in steps of 0.001. Success is monotone, and B-45's value is the limit to the step:
- case 12: B-45 named 0.338, and 0.339 is the first refused;
- case 72: B-45 named 0.1034, and 0.104 is the first refused;
- case 83: B-45 named 0.07052, and 0.071 is the first refused.

B-48's message on each is "no thickness that fits was found, but a thinner wall may fit". The tests' cases still name their values: the cube, the turn-over triangle, the M prism, the domes at rises 0.05, 0.2 and 0.5, a sine sheet, and 16- and 64-segment spheres, at offsets -1, 0 and 1. So the loss is on non-flat meshes whose solve is not exact, which are what most hand-modelled and displaced surfaces are. Suggested fix: keep the build count bounded, but when the build at the solved value fails, build once more a little below it, for example at `RoundDown(solved * 0.99)`, and name that value if it builds. Two extra builds at most. Add one of these sheets as a case to the existing theory.

**Outcome:** skipped: the fourth review round on this refusal hint, which never changes a model, so filed off the milestone as [B-51](../bugs/B-51-solidify-s-refusal-names-no-thickness-on-gentle-meshes-where-the-true-limit-sits-just-under-the-solved-one.md)

### When the solved value is above the thickness asked, it is skipped on a false premise, and the refusal says "a thinner wall may fit" although the solved value builds

`src/Carve.Core/MeshSolidify.cs:136` and `:139` (`solved < thickness`), the help at `src/Carve.Server/SolidifyTool.cs:51` ("where the solved limit does not build no thickness is named"), and B-48's Fix ("a solved value not under the thickness asked is not built: that is the case where the build of the thickness asked already failed"). Minor; rubric 1. The comment's reason is "a value not under the thickness asked is not tried, as that failed". That holds only if success is monotone, which this fix itself says it is not. The failed build was at the thickness asked, not at the solved value. Confirmed by a run on RV-181's own sheet at offset 0 (the case the new test covers). Asked 0.2, 0.19 or 0.1, the refusal is on a copy (`faces[39]` / `faces[46]` self-intersecting) and reads "no thickness that fits was found, but a thinner wall may fit". But the solve gives 0.2034, and `Solidify(steep, 0.2034, 0)` succeeds. So the one thickness solidify knows to fit is skipped, and the agent is sent thinner, where the only build left is about 1e-7. The help's sentence is also untrue here: the solved limit does build, and no thickness is named. The test passes because it checks only that a named value builds. Suggested fix: when `solved >= thickness`, either build it (still at most one extra build) and say so in words that do not call it the largest under the asked value (e.g. "a thickness that fits is {x}"), or keep the skip but drop "a thinner wall may fit" in that case. Either way, correct the comment, the help sentence and B-48's Fix. Add the steep sheet at 0.2 / offset 0 to the test, with the message it should give.

**Outcome:** fixed

Fix: the help sentence and the code comment now say a solved value not under the thickness asked is not tried, though it may build. The behaviour is filed as [B-51](../bugs/B-51-solidify-s-refusal-names-no-thickness-on-gentle-meshes-where-the-true-limit-sits-just-under-the-solved-one.md).

## Summary

RV-181's three findings are fixed. 2 Minor findings on the same hint, the fourth round on it.
