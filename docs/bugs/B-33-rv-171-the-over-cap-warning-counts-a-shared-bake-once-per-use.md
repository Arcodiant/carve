---
description: >-
  RV-171: the over-cap warning counts a shared bake once per use
---
# B-33 — RV-171: the over-cap warning counts a shared bake once per use

**Status:** In Progress

**Severity:** Major

**Milestone:** M-30

**Verify:** server-unit

## Symptom

The two findings of [RV-171](../reviews/RV-171-follow-up-review-of-m-30-s-b-32.md): B-32's over-cap warning adds a
slot's PNG bytes on every use, so a PNG shared by several meshes, levels, materials or packed slots is counted many
times and an ordinary model with no layers can warn falsely; and its text still assumes a layer stack.

Waystone's filter's answer (2026-12-20), for the person to confirm or overturn: keep counting every bake the call
needs, but add up each distinct cache key (the key `GraphBakes` caches under) once per call; keep B-32's remedy text
free of "render one mesh at a time"; word the warning for plain graph bakes and flattens alike (e.g. "the bakes this
call needs ... lower their sizes"). Tests: (a) six meshes sharing one 4096 graph material with no layers, whose one
bake fits under the cap, give no warning; (b) the RV-170 case, graph bakes plus flattens over the cap, still warns;
(c) the no-remedy test still passes. The cap stays as it is; the rest is T-310's.

## Cause

## Fix

## Verified by
