---
description: >-
  Test T-275's flips against the ridge crest traced from the fixture's field, so no edge crosses it where a flip could lie along it, and show a ridge .texgraph in the Cuts frames instead of noise
---
# T-279 — Flips tested against the field's ridge crest, and a ridge in the Cuts frames

**Status:** In Progress

**Pri:** P2

**Milestone:** M-42

**Batch:** — (standalone)

**Depends on:** T-275, T-276

**Verify:** core-unit, server-unit, scenario-cuts

## Goal

M-42's *Done when* for flips is held as written: after the flips, no edge crosses the ridge where a flip could have put
that edge along it, and the Cuts frames show a ridge being followed rather than noise.

## Scope

- Replace T-275's proxy test in `HeightFlipTests` (misfit diagonals drop under a quarter) with the Done-when test,
  measured against the ridge crest traced from the fixture's own field (`TestMeshes.DetailField()`), not the ideal
  line u + v = 1.25: the 64 x 64 texture puts the crest up to a texel off that line. For each edge crossing the crest,
  fail if its quad is flippable (T-275's rules) and the other diagonal lies along the crest. Keep T-275's other tests.
- `FlipStage.cs` (Cuts): displace by a diagonal-ridge `.texgraph` written into the run folder (as T-276's
  `FeatureStage.cs` writes its step graph, and `WornEdgesStage.cs` its wear graph) instead of noise, before and after
  flips in the wireframe; a check that the ridge's edges after flips lie along it, worked from the geometry.
- No change to the flip rule itself unless the exact test shows a real miss; then fix it in `HeightFlips.cs`.

## Notes

Raised by the person on 2026-12-01, after T-275 landed with a proxy test and noise frames (T-275's `### As built`).
A minimum-angle guard against slivers is T-280, off-milestone.

### Hand-off

Stopped by Claude Sonnet 5.5 after about 24 calls: the exact test cannot be held without a decision. No code is committed.

- **Done.** The exact test was written (the crest traced per texel row of `DetailField()` as the centroid of the rise, rows v 0.33 to 0.68; a miss is an edge crossing the crest whose quad is strictly convex, whose other diagonal is not already an edge, and whose ends are both within T of the crest without crossing it). On T-275's flips it fails: 28 misses of 152 crossing edges at T = 0.02 m (37 unflipped), 8 at 0.01, 3 at 0.005, 1 at 0.0025.
- **Why.** The misses are all at min_edge scale (edges 0.02 to 0.06 m, the crest known to a texel, 0.0625 m), where every cell near the crest has corners within 0.02 m of it, and T-275's height fit differs by sub-millimetres between the diagonals. "Along" needs a definition finer than the mesh resolves (an angle, or T well under min_edge), which the spec does not give.
- **Tried (filter's answer A: a crest-blind tie-break in `HeightFlips`).** Within a band of the fit error (2% to 20% of the quad's largest rise, as an rms), take the diagonal along which the field's second difference, probed 3 diagonals out, is under half the other's. It changes the crossings (146 down to 102) but not the misses (27 to 29). The patch (test and tie-break) is `G:\My Drive\artifacts\carve\M-42\T-279\round-1\t279-experiment.patch`; the filter answered the question as its own, the person has not.
- **Left.** The person to say what "along" means (an angle of the diagonal to the crest with ends within a quarter texel, say, and the diagonal at least min_edge long), or to accept a crest-aware flip rule (one that reads the field's ridge direction at texel scale, not from corner samples). Then the test, the rule if needed, the `FlipStage` ridge frames (a diagonal-ridge `.texgraph` written as `FeatureStage.cs` writes `step.texgraph`), `verify`, the frame review, As built.
- **Not checked.** `FlipStage.cs` untouched, no capture run, no `verify`.
