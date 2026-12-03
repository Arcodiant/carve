---
description: >-
  Found in M-43: two RunScriptLanguageTests face-budget tests timed out under verify's load (30 s and 1 min) and passed on rerun; server-unit counts 2 flaky in the test report.
---
# T-302 — RunScriptLanguageTests face-budget tests time out under load

**Status:** Open

**Pri:** P3

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

## Goal

The face-budget tests in `RunScriptLanguageTests` pass under `verify`'s load as they do alone, so `server-unit` stops
reporting them flaky.

## Scope

## Notes

- M-43 saw `The_face_budget_counts_the_mesh_a_rerun_places_with_open_mesh` time out at 30 s (T-284) and
  `The_face_budget_counts_the_meshes_a_rerun_rebuilds_with_primitive` at 1 min (T-283), each passing alone and on the
  rerun. `cairn test report --since 1d` (2026-12-02) counted 2 flaky `server-unit` runs. Find whether the test is slow
  or starved, and fix the cause rather than raising the timeout (a timeout change goes to the person).
