---
description: >-
  run_script's reference text moves to help {"tool":"run_script"}, leaving its description room under Claude Code's cut
---
# T-343 — run_script's description makes room

**Status:** Open

**Pri:** P1

**Milestone:** M-46

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** server-unit

**Perf:** skip: Carve declares no heavy suites

## Goal

`run_script`'s description has room for the `profile` argument and the profile's one-sentence account. Its reference
text moves to `help {"tool":"run_script"}`, as other tools' did (T-207), with nothing an agent can learn lost.

## Scope

- `run_script`'s description is 3,685 characters today, one under the 3,686 cap (`HelpToolTests`; measured at
  planning, 2026-12-18). Move the rules an agent needs only after a first call into a `public const string Reference`
  on `RunScriptTool`. Candidates: ownership and reruns, the source-call recording rule, the refused statements list.
  Add its row to `HelpTool.Entries` and end the description with `More: help {"tool":"run_script"} gives ...`.
- Leave the description **at most 3,100 characters**, so T-344 has about 580 characters for `profile`.
- `guide/tools.md`: `run_script`'s row gains the `help {"tool":"run_script"}` pointer (`QuickReferenceTests`).
- `guide/scripts.md`: say where the moved text now lives, if the page points to the description.
- Tests: `HelpToolTests` (the cap, and the new entry served), `QuickReferenceTests`, and a test that every sentence
  removed from the description is in the description or the `Reference`. Use a list of the moved sentences, so
  nothing is dropped in the move.

## Notes

- Behaviour does not change. No tool answer, error text or argument changes.
- This task owns `RunScriptTool.Text` for wave 1. T-342 does not touch the server.
- Write the new description's length in `### As built`.
