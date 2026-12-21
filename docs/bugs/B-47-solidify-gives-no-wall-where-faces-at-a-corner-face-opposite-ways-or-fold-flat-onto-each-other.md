---
description: >-
  Solidify gives no wall where faces at a corner face opposite ways or fold flat onto each other
---
# B-47 — Solidify gives no wall where faces at a corner face opposite ways or fold flat onto each other

**Status:** Open

**Severity:** Minor

**Milestone:** — (off-milestone)

**Verify:** core-unit

## Symptom

Found by RV-179 in M-14's review. Neither was made by M-14; both were in `MeshSolidify` before it.

1. At a corner where two faces look opposite ways (four cubes joined), the least-squares point leaves a wall 0 thick, and the result calls it approximate.
2. Faces folded exactly back on each other (a two-sided card) are accepted and get no wall.

Either should be refused, naming the vertex, or given a wall.

## Cause

## Fix

## Verified by
