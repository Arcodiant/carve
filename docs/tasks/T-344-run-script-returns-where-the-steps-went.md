---
description: >-
  run_script's profile: true returns steps by line, fn and nested script, and a step or face limit error always carries the profile
---
# T-344 — run_script returns where the steps went

**Status:** Open

**Pri:** P1

**Milestone:** M-46

**Batch:** — (standalone)

**Depends on:** T-342, T-343

**Verify:** server-unit, model-script-unit, scenario-stairs

**Perf:** skip: Carve declares no heavy suites

## Goal

An agent sees where a script's steps went. `run_script` with `profile: true` returns the profile on success. A step
or face limit error always carries it, so a run that fails says where the work was done, not just where it stopped.
The milestone's content comes with it: a sample whose expensive loop is followed by a cheap line that crosses the
limit.

## Scope

- **`profile`** (optional bool, default false) on `run_script`: argument schema, `UnknownArguments` list, and one
  sentence in the description inside T-343's room. A nested `run_script` statement's `profile` argument is accepted
  and ignored: the outer call's decides, and the nested script's work is in the outer profile.
- **The result**, under the agreed sketch (the milestone file): `profile` beside `statements` and `meshes`, with
  - `steps` `{used, budget}` and `faces` `{used, budget}`, the face figure as the budget counts it (`CountedFaces`);
  - `lines`: each `{at, runs, steps, self, faces}`, `at` being `<script>:<line>`;
  - `functions`: each `{fn | part, calls, steps, self, faces}`;
  - `scripts`: nested `run_script` runs, when there are any, each `{script, runs, steps, faces}`;
  - `stopped`: on an error only.

  In this task, faces are the totals only: per-line `faces` are 0 until T-345, and `built`/`instances`/`kept` come
  in T-345. Write the per-line `faces` field now, so T-345 does not change the shape.
- **Verbosity**:
  - `silent`: `{"ok":true,"profile":{steps,faces}}`.
  - `summary`: the totals; the top 5 lines by `steps`, merged with the top 5 by `faces` and ordered as T-342 ranks
    them; every fn and part called; the `scripts` list.
  - `full`: every line that took a step or charged a face.
- **On a step or face limit error**, whether `profile` was given or not: the error text as today, then a new line
  `profile: ` and the profile as compact JSON at the call's verbosity, with `stopped`. With `profile: true`, any other
  error that stops a run (not a read error) carries it too. The model, undo history and journal stay as before the
  call; the existing tests' `StartsWith` checks still hold.
- **`<script>`**: the script's file name, as nested errors name it; `source` for a call's inline source. A nested
  source statement is `source(<file>:<line>)`. At `full`, `scripts` entries also give the full path.
- **Content**:
  - `samples/over-budget.carvescript` (LF line ends, edited by hand): a `param` sets the size of a computation-only
    loop (no tool calls in it, see B-19). At the default, the loop stays under 1,000,000 steps and a later cheap
    statement crosses the limit. At a smaller value it runs. Its header comment says what it shows.
  - Tests run it as written: at the default, the error names the cheap line, `stopped` is that line, the loop's line
    ranks first by `steps`, and the model is as before the call. At the small value, `profile: true` gives totals
    equal to the run's steps.
  - `help {"tool":"run_script"}` gains a worked example: the sample's call and its profile, abbreviated.
  - `help {"topic":"scripts"}` (`ScriptsTopic`) and `guide/scripts.md` say what the profile is, when it comes, and
    what `steps` and `self` mean. `guide/tools.md`'s row names `profile`.
- **Tests** (`tests/Carve.Server.Tests`, unit tier, on `ToolHarness`):
  - each verbosity's shape;
  - the error line on both budgets, with and without `profile`;
  - a nested script's lines keyed by its own file;
  - an inline source;
  - the order deterministic over two runs;
  - `profile` refused when not a bool, naming it.

## Notes

- Decided at planning: the profile is counted always and returned on success only when asked (the person,
  2026-12-18). `profile: true` carrying it on other errors is the planner's choice, for the person to confirm.
- The plant for T-347's round is a lookup table rebuilt inside a loop. **Keep that shape out of the sample, the help
  and the guide**, and do not print a fix (no "move it out of the loop"). The sample's expensive loop is a different
  computation, so the round tests whether the profile leads an agent to the cause (M-36's lesson: a plant whose fix
  is printed in help is not met).
- This task decides the error text format and `<script>` naming that T-345, T-346 and T-347 read. Write both in
  `### As built`.
- `scenario-stairs` is on `**Verify:**` because its `BudgetStage` reads the face-limit error text, which now gains a
  line.
