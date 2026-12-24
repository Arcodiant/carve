---
description: >-
  Review of M-48, round 2
---
# RV-213 — Review of M-48, round 2

**Status:** Answered

**Reviews:** M-48

**Round:** 2

**Previous:** RV-212

**Diff:** 79611d971156f14790fa1a399d21c30ce0c5c1d0 against origin/main

**Criteria:** e313a21052a80a3fee4b73d5377f88b3a82ea609

**Reviewer:** claude-opus-5-5 (one reviewer: the answers to RV-212 and the fix commits 5d550c48, f917d77e)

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

## Findings: the answers to RV-212 and the fixes (claude-opus-5-5)

### `A`'s radii are checked before F.6.6 scales them, so `path` still draws far past ±16 UV and still reaches MostSteps
`src/Patina.Graphs/Nodes/Drawing/PathData.cs:112` checks the radii as written. `:218` then scales both radii by sqrt(lambda). lambda has no bound when one radius is small against the chord, and nothing checks the result. Probe (the real Debug `Patina.Graphs.dll`, a scratch console outside the repo): `M 0 0 A 16 0.000001 0 0 1 0 1` checks clean. At 8192 it flattens to **65,537 points (MostSteps reached)**, its points go out to **8e6 UV**, and its longest chord is 3.1e6 texels. `M 0 0.4 A 16 0.000001 0 0 1 0 0.6` reaches 1.6e6 UV. The sagitta at the far vertex is about 19 texels, against the 1/256 bound. By my reasoning this is off the image: near any in-image point the chord error is about 1e-3 texel. So I expect no visible change, but I did not render it. Still, the ruling ("faults beyond ±16 UV") does not hold for `A`, and these texts are false:
- `Flattening.cs:17-19`: MostSteps is "a backstop never reached by what the nodes take ... the 1/256 bound holds".
- `PathData.cs:17-18`: "Every point and arc radius is within MostReach ... so at 8192 no curve comes near MostSteps".
- RV-212's answer: "Under MostReach no curve nears MostSteps at 8192 (the most is about 14,600)".

`AtTheReachNoCurveComesNearMostStepsAt8192` (`PathCurvesTests.cs:231`) tries only scaling with equal radii (22.6), so it misses this case. The fix is to check the scaled radii, or the arc's extent, against MostReach.

**Outcome:** fixed

Fix: By the filter's ruling (Waystone's filter for the person, 2026-12-23; the person to confirm or overturn): `PathData`'s `A` checks the radii after F.6.6 scales them against `MostReach` and faults past it ("command n 'A' has an arc radius past 16 UV either way once scaled up to reach its end point (SVG F.6.6)..."). Both of the review's cases fault (`EveryNewFaultNamesTheCommand`), as does a half-turn scaled to 16.00008. The old "scaled-up half at 22.6" row now faults too and is replaced by one scaled to exactly 16. The new `AtTheReachAFlatArcStaysUnderMostStepsAndWithinTheBound` checks clean, and holds under half of `MostSteps` with every chord's midpoint within `Flattening.Tolerance` of the true ellipse at 8192, for the flattest arc at full reach (`A 16 0.000001`, unscaled) and for one scaled up by 32 to rx 16. Correction to RV-212's answer: "Under MostReach no curve nears MostSteps at 8192" was false for `A` until this fix; it holds now that the scaled radii are bounded too. `Flattening.cs` and `PathData.cs`'s summaries say so, and `guide/patina/nodes.md` gives the limit "also once scaled up to fit".

### The border check cannot fail on a core wrap in any sample; its break is a synthetic roll of the image
`scenarios/Carve.Scenario.Patina/DrawingStage.cs:164-177` (CheckBorder) and `:510` (the "marks moved across the image's edge" break). This is the same pattern as RV-212's halo finding. Every mark in the four samples stays inside the image once its `rect` is applied:
- phosphor-trace and orbits are clipped at 0.92 and 0.94;
- bezel's keys and frame end at 0.06 to 0.94;
- ringed-planet's ring reaches u 0.913, about 44 texels in.

So a core that wrapped marks across the image's edge would draw the same texels, and CheckBorder would still pass. It can fail only when the `rect` clip also fails, and the 2048 clip check already catches that. `Rolled` moves the whole decoded export by half an image. That shows the check can fail on some image. It does not show the stage detects a wrap: RV-212's answer, "a mark the core wrapped ... here it fails ... ringed-planet included", reads more into it than it shows. The check also cannot tell a wrap from a mark correctly clipped at the image's edge, because both put texels in the outer 2. A test that could fail would draw a mark across the edge, as the opened-rect trace export at `:395-398` already does, and check that the opposite edge stays background. The doc comment at `:164-168` says the same as the answer.

**Outcome:** fixed

Fix: By the filter's ruling (Waystone's filter for the person, 2026-12-23; the person to confirm or overturn): `CheckBorder` and its `Rolled` break are removed. Every sample's marks stay inside its `rect`, which the 2048 clip check already holds. The new `CheckWrap` uses the export with phosphor-trace's `rect` opened to 0..1 (`drawing-phosphor-trace-rect-open`). There the trace crosses the right edge, so the right column must hold it, and the left 8 columns, where a wrapping core would put it, must stay background. Its break "the trace wrapped across the image's edge" copies the trace's right-column texels to the left column of that export, and the check fails on it. A wrap made in the core is held at the unit level: `DrawingCoreTests`' broken copy "the clip wrapping" fails "nothing wraps", a line across the right edge with `rect` 0..1 (T-376), so no unit copy was added.

### The ring break checks a pasted copy of the check, not the check itself
`scenarios/Carve.Scenario.Patina/DrawingStage.cs:454-458`. The clip, halo, border and silhouette breaks call the real check functions (`CheckClip`, `CheckHalo`, `CheckBorder`, `CheckSilhouette`). The new "the ring not drawn outside the planet's disc" break instead re-types the condition and message of `:436` inside its lambda. If someone later loosens `:436`, the break still passes against its own copy. Today the two match. A `CheckRing(checks, texels)` called from both places would give the same guarantee the other breaks have.

**Outcome:** fixed

Fix: `CheckRing(checks, texels)` holds the condition and message. The stage and the "ring not drawn outside the planet's disc" break both call it.

### CLAUDE.md's Patina.Server.Tests row says "three" regression classes and lists five
`CLAUDE.md:127`. The fix added `PhosphorTraceBoundedMemoryTests` to a sentence that reads "and three `regression` classes (suite `patina-regression`), each starting the real `patina`". It now lists five: PatinaProcessTests, ExportBoundedMemoryTests, TransformDistanceBoundedMemoryTests, TextBoundedMemoryTests and PhosphorTraceBoundedMemoryTests. The count was already off by one before, and the fix edited the sentence without correcting it.

**Outcome:** fixed

Fix: The row now says "five `regression` classes".

## Summary

Round 2 checks that RV-212's answers hold, by one reviewer reading the fixes. (1) fill clip at rect top/bottom: holds. The new test fails on the old code (0.875/0 vs 0.9/0.05), and the per-edge band build matches the old bands for every crossing. (2) d at the cap allocating GB: holds. A 590-cubic d checks in about 130 ms and 134 MB at 8192 (measured), and MostPoints bounds evaluation. The reach half has a gap in A's scaled radii (finding 1). (3) MostSteps breaks 1/256: holds only partly, because A with one tiny radius still reaches MostSteps and 8e6 UV (finding 1). (4) arc vs path's A test: holds. The test compares at 1 level and the flipped-sweep copy differs in over 200 texels. (5) Predict's luma default changing TextStage: holds. With null thresholds Predict is identical to origin/main (red >= 128, size 64, spread 1), and so is ByFace for the grid and TextStage. (6) no tile-edge check: answered with a check that cannot fail on the fault (finding 2). (7) halo at edge: holds as answered, shown failing with the rect opened. (8) checks never shown failing: holds. Each break runs the real check except the ring break, which runs a copy (finding 3). (9) cube classes 150/60: holds, ruled and recorded at the constants and in As built; no threshold moved. (10) CLAUDE.md/est-seconds: holds, the class is named and the estimate is 1450 (the row's count is wrong, finding 4). (11) stale 1/4-texel comments: holds, apart from the new MostSteps comment (finding 1). (12) TextStage comment/As built: holds. (13) catalogue "every size": holds.
