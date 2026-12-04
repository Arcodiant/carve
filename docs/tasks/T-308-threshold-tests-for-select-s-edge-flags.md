---
description: >-
  MeshQueryTests' edge-flag test cannot tell a wrong threshold for vertical, horizontal or sharp from the right one (RV-153)
---
# T-308 — Threshold tests for select's edge flags

**Status:** Open

**Pri:** P3

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** T-303

**Verify:** core-unit

## Goal

A wrong threshold in one of select's edge flags (`vertical`, `horizontal`, `sharp`) fails a test.

## Scope

- In `tests/Carve.Core.Tests/MeshQueryTests.cs`, meshes whose edges sit just either side of each threshold: a
  dihedral angle of 29 and 31 degrees for `sharp`, `dir.y` of 0.989 and 0.991 for `vertical`, 0.009 and 0.011 (and
  the negatives) for `horizontal`; each flag holds the one inside and not the one outside.
- Correct the comment on `An_edge_flag_is_its_comparison`: the 16 x 9 sphere's angles are all under 30 and its
  `dir.y` values are far from the thresholds, so it does not tell them apart.

## Notes

- Filed from RV-153 (the second round on RV-152's third finding), per the rule to file a recurring Nit and close.
