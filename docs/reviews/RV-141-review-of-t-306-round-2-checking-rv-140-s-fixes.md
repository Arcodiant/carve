---
description: >-
  Review of T-306, round 2: checking RV-140's fixes
---
# RV-141 — Review of T-306, round 2: checking RV-140's fixes

**Status:** Answered

**Reviews:** T-306

**Round:** 2

**Previous:** RV-140

**Diff:** be441b990bcbd7e885c2e954483517e9933f5a8a against origin/main

**Reviewer:** claude-opus-5-5 (one fresh agent)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

No defects found in either fix. Checked with a throwaway probe (deleted), each with the normal both ways: `PlaneCut.Section` on the cube's top and bottom (area 1), the L-block ledge and an inverted L overhang at y = 1 and the L at x = 1 (one closed loop, area 2), a single quad in the plane and a quad with a hole in the plane (16 and -4), a box missing its top cut at the rim, at the floor and mid-height (area 1, closed), a hollow box at mid-height (16 and -4) and at its cavity ceiling, floor and outer top (16), the dais at its holed top, socket floors, bottom and peg caps (1168, 1200, 1200, 18), a plane through a vertex only and along one edge (empty): no open polylines, areas the same either way round and signs right. `Align.Place` on 20,000 random min/max moves with targets from 1e-3 to 1e5: every one landed on the float target except 6 tiny targets (around 1e-5) moved to from over 2^29 times as far away, which miss by one float step (about 1e-12); a far move with a double target (to.mesh plus gap), centre (within half a float step), already in place (the same mesh, zero offset), morph target deltas kept, every vertex moved and its id kept, offset the double offset as a float. The existing `AlignSectionTests` pass.

## Summary

Both RV-140 fixes hold: an in-plane face now gives a closed outline with the same area and correct signs whichever way the normal points, and align lands a min or max on its float target for any realistic far move; nothing the fixes touched broke.
