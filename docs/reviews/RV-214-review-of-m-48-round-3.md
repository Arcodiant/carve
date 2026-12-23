---
description: >-
  Review of M-48, round 3
---
# RV-214 — Review of M-48, round 3

**Status:** Answered

**Reviews:** M-48

**Round:** 3

**Previous:** RV-213

**Diff:** 12116b07df24cf5a4a8cc211d5c27cec6f83247c against origin/main

**Criteria:** e313a21052a80a3fee4b73d5377f88b3a82ea609

**Reviewer:** claude-opus-5-5 (one reviewer: the answers to RV-213 and the fix commits 7008937a, 2c8eef8f)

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

## Findings: the answers to RV-213 and the fixes (claude-opus-5-5)

### The scaled-radii check refuses a flat arc that stays well inside the ±16 reach
`src/Patina.Graphs/Nodes/Drawing/PathData.cs:226` faults whenever F.6.6 scales a radius past 16. It does not look at where the arc actually goes. When the chord runs diagonally, half the chord can be longer than 16 while every point stays within reach. F.6.6 then scales `rx` to half the chord, and the arc is refused. A probe against the built Debug `Patina.Graphs.dll` (a scratch console outside the repo) shows two cases:
- `M -12 -12 A 16 0.001 45 0 1 12 12` faults with "command 2 'A' has an arc radius past 16 UV either way once scaled up ...". SVG draws it as a near-straight half-ellipse between (-12,-12) and (12,12). Its major vertices are the endpoints, and it bulges about 0.001 UV, so no point goes past |12|.
- `M -16 -16 L 16 16` checks clean, while the same span as a flat `A` (`M -16 -16 A 16 0.001 45 0 1 16 16`) faults.

So the fault message's reason, "past 16 UV ... the most allowed", does not hold for these arcs. The rule follows the ruling's letter ("radii after F.6.6 scaling against the reach"), and `guide/patina/nodes.md:93` states it. It does not follow the ruling's purpose: nothing should draw beyond ±16 UV. These arcs lie far outside the 0..1 image, so this is low in practice. The person should either accept it as the ruled limit or have the check bound the arc's extent instead (RV-213's other option).

**Outcome:** no change needed: Waystone's filter ruled for the person (2026-12-23, for the person to confirm or overturn) that the limit is on an arc's radii after SVG scales them, not on its drawn extent, as guide/patina/nodes.md states; it refuses only arcs far off the 0..1 image, and the fault message already names the scaled radius

## Summary

Round 3 checks that RV-213's answers hold, by one reviewer reading the fixes. (1) A's scaled radii: holds. The review's two cases and a scaled 16.00008 now fault, the flat-arc test and the reach rows pass (run: 59/59 in PathCurvesTests + DrawingCoreTests), and the Flattening/PathData/guide texts are true. The new check also refuses some in-reach diagonal arcs (the finding). (2) border check: holds. CheckWrap runs on the rect-open trace export, whose round-capped end reaches about 1.5 texels past u 1, so a wrapping core would mark columns 0-1. Its break's regex matches the message. DrawingCoreTests' "the clip wrapping" copy really draws a line (0.5,0.5)-(1.5,0.5) with rect 0..1 shifted by -1 and fails "nothing wraps". The dropped CheckBorder guarded nothing the byte-for-byte PNG compare and the 2048 clip don't (ringed-planet has no rect, but its export is compared byte for byte). The As built at T-380:79-86 is accurate. The only drawing-breaks.txt in the worktree (ignored, 14:33) predates the fix, so CheckWrap has not been seen to run here. (3) CheckRing: holds. The stage and the break both call it. (4) CLAUDE.md "five": holds.
