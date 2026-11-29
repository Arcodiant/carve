---
description: >-
  A script that defines many small meshes slows down with each mesh already made. samples/stairs.carvescript (one define_mesh per step), run_script on the real server from scenario-stairs: steps 250 = 0.3 s, 500 = 1.9 s, 1000 = 6.9 s, 2000 = 50.2 s; steps 50000 (about 41,667 meshes to pass the 250,000-face budget) ran past 600 s. Each statement's cost grows with the number of meshes, so the total is worse than quadratic. Expected: roughly linear in statements. Found by T-248; off-milestone.
---
# B-19 — run_script cost grows faster than the mesh count: 2,000 meshes take 50 s

**Status:** Open

**Severity:** Major

**Milestone:** — (off-milestone)

## Symptom

## Cause

## Fix

## Verified by
