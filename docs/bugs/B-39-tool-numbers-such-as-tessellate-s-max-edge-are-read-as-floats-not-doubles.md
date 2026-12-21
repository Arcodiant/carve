---
description: >-
  Tool numbers such as tessellate's max_edge are read as floats, not doubles
---
# B-39 — Tool numbers such as tessellate's max_edge are read as floats, not doubles

**Status:** Open

**Severity:** Minor

**Milestone:** — (off-milestone)

## Symptom

`tessellate {max_edge: 0.01}` on the CRT face's 0.30 m edge gives a different grid from Core's `Tessellation.Tessellate(mesh, 0.01)`: 1,288 new vertices against 1,406 (found by T-358's byte compare with `samples/crt-face.carve`). The 0.30 m edge sits exactly on a 0.01 boundary, so a max_edge a hair under 0.01 splits it into one more piece. Away from such a boundary the two agree.

## Cause

`MeshToolSupport.Number` returns `float?`, so a JSON 0.01 arrives as 0.00999999978 once widened to the double Core takes. Tools that read doubles by hand (`bulge`'s `depth` and `rim_angle`, T-357) do not have it. T-358 works around it in the samples only: they are built with `(double)(float)max_edge`.

## Fix

Read the tools' numbers as doubles where Core takes doubles (`tessellate`'s `max_edge` first; audit the other `Number` callers), then rebuild the samples with plain 0.01 and 0.001.

## Verified by
