---
description: >-
  scenario-cuts is split into suites that each stay under two thirds of their timeout, the bulge, dish and section stages in one of their own
---
# T-395 — Split scenario-cuts so it stays under two thirds of its timeout

**Status:** Open

**Pri:** P3

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** scenario-cuts

## Goal

scenario-cuts runs well inside its 300 s timeout again, even under load, so a busy runner does not time it out.

## Scope

- Pick the stages each suite runs by a stage filter, as scenario-patina does (`--Patina:Stages=`, `PatinaStages.For`,
  T-172). Give the M-45 stages (`BulgeStage`, `DishStage`, their section frames) a suite of their own, for example
  `scenario-cuts-bulge`, and split the rest further if the timings call for it.
- Each suite has honest `est-seconds` and runs under two thirds of its timeout on a loaded runner.
- Update the `Carve.Scenario.Cuts` row in `CLAUDE.md`, and any member `**Verify:**` lines or docs that name the suite.

## Notes

- **Why** (M-45, 2026-12-21): with the bulge and dish stages, scenario-cuts took about 130 s when the machine was
  quiet, and 172 s, about 219 s and 236 s under load, against its 300 s timeout. The person chose to record this
  split and leave it for now, rather than raising the timeout.
- The bulge and dish stages take about 45 s each. Most of the rest is the earlier stages.
