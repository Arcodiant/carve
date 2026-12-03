---
description: >-
  Narrow sweep's segment-length fold rule on pitched corners so it refuses only segments where a side face actually turns inward
---
# T-307 — Sweep: refuse a pitched segment only where a side face turns inward

**Status:** Open

**Pri:** P3

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

## Goal

`Sweep.Problems`' segment-length rule (the start ring's offset along a segment minus the end ring's, over the outline points) is exact on a planar bend. On a corner that both turns and pitches it also refuses some segments whose sweep would not fold. Refuse a pitched segment only where a side face actually turns inward (points toward the centreline), still with no margin, so it refuses every fold, including those `check` cannot see, and nothing that is not one.

## Scope

## Notes

- Filed from M-43's round-2 fix of RV-137 (Opus 5.5), under Waystone's filter's ruling of 2026-12-03 (for the person to confirm or overturn): refuse folds, including those `check` cannot see; refuse nothing on a margin. The length rule is kept as built until this lands; the twist rule, the 135-degree limit and `TryBuild` stay as they are.
- Figures from a throwaway program at `%TEMP%\sweepfold` on the machine that ran it (not committed; it compiles Carve.Core's source with a copy of `Sweep` whose `Build` can bypass `Problems`, and generates paths from a seed): 40,000 random open and closed 3- to 5-point paths, `up` +y, the 0.2 square and the 0.1 x 0.06 L outline. Of the paths refused by the fold rules alone, 5,633 pitched paths would have built with `check` silent, all by the length rule. Among them, 4,275 of the 4,414 square-outline cases had a side face pointing in toward the centreline on the refused segment (real folds). On 20,000 planar paths it was 0.
- Test set: the 139 square-outline cases with no inward side face (the candidates for wrongly refused paths), plus the L-outline cases, which were not classified because the inward-face test used there assumes a convex outline. The program must be rewritten or regenerated to get them back, since it is not committed. Use the same seeds and distribution, or commit the chosen paths as test data.
- Inward means the face normal dotted with the offset from the segment's centreline (perpendicular to the segment) is negative. That only holds for a convex outline; a concave one (the L) needs a sounder test, e.g. comparing each side face's normal with the same face's normal on a straight run.
