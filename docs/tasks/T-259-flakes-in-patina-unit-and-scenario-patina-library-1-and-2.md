---
description: >-
  Flakes in patina-unit and scenario-patina-library-1 and -2
---
# T-259 — Flakes in patina-unit and scenario-patina-library-1 and -2

**Status:** Open

**Pri:** P2

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

## Goal

The suites that flaked in M-10's span pass or fail on the code alone.

## Scope

- `cairn test report --since 2d` on 2026-11-29 (M-10's retrospective) showed one flaky run each in `patina-unit`, `scenario-patina-library-1` and `scenario-patina-library-2`. The window also covers M-35's work.
- Find the test or stage that flaked in each from the runs' logs, and fix the cause, or file it against the repo that owns it.
- 788 passes' logs could not be read on this machine, so a retry into a pass elsewhere is not counted; the true rate may be higher.

## Notes
