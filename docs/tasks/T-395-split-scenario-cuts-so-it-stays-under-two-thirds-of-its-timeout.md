---
description: >-
  scenario-cuts is split into suites that each stay under two thirds of their timeout, the bulge, dish and section stages in one of their own
---
# T-395 — Split scenario-cuts so it stays under two thirds of its timeout

**Status:** In Progress

**Pri:** P1

**Milestone:** M-45

**Batch:** — (standalone)

**Depends on:** T-393

**Verify:** scenario-cuts, scenario-cuts-bulge, scenario-cuts-dish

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
- **Brought into M-45** (the person, 2026-12-22): the final milestone verify failed only on scenario-cuts, stopped at
  its 300 s timeout on a shared runner after the RV-180 fixes added a seventh frame and new controls. Every check it
  reached had passed.

### As built

Written by Sonnet 5.5.

- `--Cuts:Stages=` (`CutsStages.SelectionKey`, `CutsStages.For`, read by `CutsScenario` through `IConfiguration`, as patina's): `base` is every stage but the bulge and the dish, `bulge` is `BulgeStage`, `dish` is `DishStage`, unset, empty or `all` is every stage, anything else is refused. No check, stage or frame changed.
- `tests.json`: `scenario-cuts` (base, est 50 s), `scenario-cuts-bulge` (est 115 s), `scenario-cuts-dish` (est 75 s), each with the old inputs and the 300 s timeout (not raised). Measured on a quiet machine, each share alone: base 48 s, bulge 110 s, dish 70 s. The bulge and dish were split from each other because together they would be about 180 s, past two thirds (200 s) once the runner is loaded.
- The `Verify:` lines of T-358 (bulge), T-359 (dish) and T-393 (both) now name the suite that runs their stages; the `Carve.Scenario.Cuts` row in `CLAUDE.md` says how the stages are picked.
- Not checked: the bulge suite at 110 s is about 55 % of its timeout on a quiet machine, so a runner more than 1.8 times slower would still pass 200 s only narrowly; a further split of `BulgeStage` is not possible without changing the stage.
