---
description: >-
  Optional profiling of a script run: steps, faces and calls by function, part and line, on success and on a limit error
---
# M-46 — Where a script spent its budget

**Status:** Planned

**Depends on:** M-35, M-36

**One-liner:** *Optional profiling of a script run: steps, faces and calls by function, part and line, on success and on a limit error*

## What this milestone delivers

When a run hits the step or face budget, the error names the line where it stopped, not where the work was done. A
profile shows where it went.

- Optional profiling: steps, faces made and call counts by function, part and source line, with work done directly
  kept apart from work in nested calls.
- The most expensive places and the budget totals are returned on success and with a limit error. Reused part
  placements are flagged.
- The budgets stay fixed ([D-8](../design/D-8-scripts-the-call-journal-and-atomic-edits.md), *Budgets*).

Content: a script with a deliberately expensive loop followed by a cheap statement that crosses the limit. The report
names the loop and the failing line, and the model is rolled back.

## Why

From the VT-82 terminal build's feature request, filed as
[carve#4](https://github.com/Arcodiant/carve/issues/4) (2026-12-18). The build hit the step limit while making a
cable. Moving a lookup table out of a lettering loop earlier in the script freed enough steps, but nothing in the
error pointed there.

## Open at planning

- Whether profiling is an argument to `run_script` or always on, and what it costs.
- How much of the profile is returned at each verbosity.
- How a kept (not rebuilt) placement is counted on a rerun.

## Required tasks

Not planned yet.

## Retrospective
