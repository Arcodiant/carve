---
description: >-
  scenario-stairs gains a profile stage: the expensive-loop sample at the step limit and a part rerun's kept placements, through the real carve
---
# T-346 — scenario-stairs: the profile through the real server

**Status:** Open

**Pri:** P2

**Milestone:** M-46

**Batch:** — (standalone)

**Depends on:** T-345

**Verify:** scenario-stairs

**Perf:** skip: Carve declares no heavy suites

## Goal

The profile is shown through the real `carve` process: the over-budget sample at the step limit, a successful
profiled run, and a part script's rerun with its kept placements. The scenario's regression suite holds them.

## Scope

- **`scenarios/Carve.Scenario.Stairs/ProfileStage.cs`** (an `IStairsStage`), and one line in `StairsStages.cs` after
  `BudgetStage`:
  1. Copy `samples/over-budget.carvescript` into the run folder and run it at its default. The tool error names the
     cheap line. The text after `profile: ` parses as JSON with `stopped` on that line and the loop's line first by
     `steps`. `steps.used` is 1,000,001. The model's snapshot is unchanged, as `BudgetStage` checks.
  2. Run it at its small value with `profile: true` at each verbosity: silent gives totals only; summary gives at most
     10 lines; full gives every line that took a step. `steps.used` is equal at all three.
  3. Write a small part script (one part placed three times) into the run folder and run it twice. The first run
     shows built 1 and instances 2. The rerun shows kept 1, instances 2 and 0 body steps. `faces.used` equals the
     created meshes' face count from `get_mesh` on both runs.
- Every expected number is worked in the stage from the script's text, not read back from a first run.
- `run.json` records each call and answer. The stage takes no frames: the profile is text.

## Notes

- Only through the product's MCP tools; no reach into the server's internals (CLAUDE.md, *Scenarios are extensions*).
- If a stage figure disagrees with T-345's unit tests, the product is wrong until shown otherwise. Report it; do not
  loosen the stage.
- Run it as a queued `scenario-stairs` run through `verify`, and say so in `### As built`.
