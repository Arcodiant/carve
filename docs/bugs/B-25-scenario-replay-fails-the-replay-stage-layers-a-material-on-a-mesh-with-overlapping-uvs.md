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

Confirmed: T-267 added `define_layer` on `iron` to `EveryToolStage` (the replay stage), and its own
verify passed `scenario-replay` before T-268 landed. T-268 made `render` flatten a layered material and refuse a mesh
whose UVs overlap; T-268's `**Verify:**` did not name `scenario-replay`, so nothing ran the two together.

## Fix

Model: Sonnet. The replay stage (`EveryToolStage.cs`) now calls `unwrap` on `plate` right after its box `project_uvs` and
`set_uvs`, so the mask's mesh has non-overlapping UVs before `render` flattens `iron`'s layers. All three layer tools
are still called. `render`'s refusal (T-268) is unchanged. The replay has no stored goldens, so no frames moved.
A later member's verify should name `scenario-replay` when it changes what `render` accepts.

## Verified by

Model: Sonnet. `cairn bug B-25 verify`: `scenario-replay` ran and passed (it failed at `replay-before` before the
change); `server-unit` carried.
