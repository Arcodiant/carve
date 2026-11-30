---
description: >-
  open does not report a mesh's health warnings until the first edit
---
# B-17 — open does not report a mesh's health warnings until the first edit

**Status:** Open

**Severity:** Minor

**Milestone:** — (off-milestone)

## Symptom

Found by M-10's T-216 acceptance round 1 (2026-11-29). `open` on `planted/barrel-start.carve` (a cylinder with one ring-3 vertex moved 0.004 m, leaving faces 36 and 37 non-planar) reported no health warning; the non-planar warning first appeared in the result of the first edit. An agent opening a file is not told what is wrong with it until it changes something. Filed off-milestone by the person's decision.

## Cause

## Fix

## Verified by
