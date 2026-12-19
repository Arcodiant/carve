---
description: >-
  scenario-replay fails: the replay stage layers a material on a mesh with overlapping UVs
---
# B-25 — scenario-replay fails: the replay stage layers a material on a mesh with overlapping UVs

**Status:** In Progress

**Severity:** Major

**Milestone:** M-30

**Verify:** scenario-replay, server-unit

## Symptom

`cairn milestone M-30 verify` (2026-12-18) fails `scenario-replay`: capturing `replay-before`, `render` returns a tool
error: `materials['iron'].layers['paint'].mask: mesh 'plate': the UVs overlap, so a texel would show two faces`.

## Cause

Suspected, to be confirmed: T-267 added `define_layer` on `iron` to `EveryToolStage` (the replay stage), and its own
verify passed `scenario-replay` before T-268 landed. T-268 made `render` flatten a layered material and refuse a mesh
whose UVs overlap; T-268's `**Verify:**` did not name `scenario-replay`, so nothing ran the two together.

## Fix

## Verified by
