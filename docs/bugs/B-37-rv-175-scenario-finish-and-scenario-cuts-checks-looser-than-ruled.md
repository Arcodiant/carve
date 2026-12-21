---
description: >-
  RV-175: scenario-finish and scenario-cuts checks looser than ruled
---
# B-37 — RV-175: scenario-finish and scenario-cuts checks looser than ruled

**Status:** In Progress

**Severity:** Major

**Milestone:** M-14

**Verify:** scenario-cuts, scenario-finish

## Symptom

The scenario findings of [RV-175](../reviews/RV-175-review-of-m-14.md):

1. scenario-finish counts the background in its contrast check; three crate frames have a face spread of 15 against 25.
2. Its colour tolerances are 5, 4 and 3 where 4 (`#3C3C3C`) and 2 were ruled, on flat frames too.
3. `solidify-offsets` has no contrast check and a spread of 0.
4. Its normals and wireframe checks pass with 5 to 10 % of probes wrong.
5. The crate's viewer check would pass a flat silhouette, and its order half is missing.
6. `SolidifyStage` predicts copied colours from the product's own answer.
7. `rounds-soft` and `solidify-soft-lip` never reach the smooth frames, and two crease checks pass on no sample.
8. The mouth bevel's width and the 2-segment corner's arc are not checked.
9. A misspelt `CARVE_CUTS_ONLY` runs no stage and passes.

A smooth-frame number that cannot meet the ruled 4 and 2 goes to the person with its measured worst per colour.

## Cause

## Fix

## Verified by
