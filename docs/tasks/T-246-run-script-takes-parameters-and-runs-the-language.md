---
description: >-
  run_script runs M-35's language with params given in the call, a face budget, named results and nested run_script statements, and the staircase sample
---
# T-246 — run_script takes parameters and runs the language

**Status:** In Progress

**Pri:** P1

**Milestone:** M-35

**Batch:** — (standalone)

**Depends on:** T-245

**Verify:** core-unit, server-unit, scenario-replay, scenario-gatehouse

**Perf:** skip: Carve declares no heavy suites

## Goal

An agent calls `run_script {path: "stairs.carvescript", params: {steps: 12}}` and gets twelve steps with no file edit. `save_script` afterwards writes that `run_script` line, and a script may run another.

## Scope

- **`run_script` on T-245's interpreter.** `RunScriptTool.RunStatements` becomes the host: each tool statement is still the served `McpServerTool`, with the same checks and refusals and the script's folder as `ToolFolder`. The run is still one undo step under `ModelStore.Batch`, all or nothing, and an error still names its line.
- **`params`**: a new optional object argument. T-245's refusals apply before anything runs.
- **Named results** (the person: the full result): for a `let r = tool(...)` statement, `r` is the tool's result at verbosity `full`, whatever verbosity the statement passed. Find the least invasive way to get it without changing what the call does to the model, and say what it is.
- **The face budget** (the person: fixed, **250,000**): the faces held by the meshes this run created, counted after each statement. Passing it is `line L: the script passed its budget of 250,000 faces` and keeps nothing. "The meshes this run created" is computed in **one place**: the meshes whose names were absent before the run or were made by `define_mesh` (or a generator) in it, with nested runs included. T-247 builds ownership on the same set; write it in `### As built`.
- **Nested runs** (the person): `run_script` leaves `RunScriptTool.Refused`.
  - Its path resolves against the calling script's folder.
  - Depth is capped at 8, and a cycle is refused naming the chain (`a.carvescript > b.carvescript > a.carvescript`).
  - The step and face budgets are shared across the whole run.
  - It is still one undo step.
- **The journal** (the person: export the run_script call): a successful run journals **one** entry, `run_script` with its path and the params as given, not the expanded statements. This reverses T-233's inline rule on the person's ruling of 2026-11-28; change the checks that held it, and name them in `### As built`. A script that starts with `clear()` or a whole-model `open(...)` restarts the journal at that entry. The entry keeps the script's SHA-256.
- **`save_script`**: writes `run_script(path: ..., params: {...})` with the path relative to the exported file's folder. If the script's bytes no longer match the hash the run journalled, it warns, naming the file: a replay will not match until the script is put back.
- **The sample** (content, the person: the staircase): `samples/stairs.carvescript`, the milestone's sketch:
  - `param steps = 8`, `param rise = 0.18`, `let going = 0.28`, `let width = 1.0`;
  - one solid block per step from the floor to its tread, a mesh `step<i>` each;
  - it uses a `fn`, a loop and `#` comments.
  It is the worked example of `help {"topic":"scripts"}`. A `unit` test runs it at the default and at steps 4 and 12 in `ToolHarness`, checking each mesh's counts and bounds, and runs the topic's examples as written.
- **Descriptions**: `run_script`'s description gains `params` and one worked call, and stays at 3,686 characters or less (`HelpToolTests`). The language's reference (grammar summary, built-ins, budgets, nesting) goes into the `scripts` help topic.
- **scenario-replay**: `run_script` is now a statement. Move it between `EveryToolStage`'s lists, and add a nested run to the every-tool script so the export-and-replay invariant covers it. scenario-gatehouse must stay green unchanged.
- **Tests** (`unit`, `ToolHarness`):
  - params, defaults and refusals;
  - named results at quiet verbosity;
  - the face budget, just under and over, keeping nothing;
  - nesting: relative paths, depth 8 and 9, a cycle, and a shared budget;
  - the journal entry and the restart;
  - save_script's line, relative path and stale-hash warning;
  - export then replay bit-exact from `clear` (an M-34 script, the staircase, a nested pair);
  - every M-34 `RunScriptToolTests` case, changed only where the journal ruling changes it.
  Add a break table in `### As built`.
- **`README.md`**: params, the language in a few lines, the staircase call, nesting.

## Notes

- **Decides an architecture** (the host over the served tools, and the created-mesh set). Opus.
- Reads T-243, T-244 and T-245's `### As built`, and T-233's.
- **Pins** (the person may re-take): the tools/list digest and `run_script`'s description, and the `scripts` help topic's text. Name each one re-taken in `### As built`. The tool count does not change in this task. Any other pin or byte baseline that moves: ask.
- **Ask, don't land.** For example, if a tool cannot answer `full` without a change to its own code.
- Hand off at about 60 tool calls. This task is broad, so plan for a second agent: write a hand-off note in `### As built` when you stop. Rebase (never merge) onto `origin/milestone/M-35`. Run `finish` from inside the worktree and leave the folder.

### As built

Two agents, both on Opus 5.5 (`claude-opus-5-5`): the first built the code and tests to a 60-call checkpoint; the second finished the help summary, the `save_script` description, the README, scenario-replay, ran the suites and `verify`, and wrote this.

**The host.** `RunScriptTool.Host` is the interpreter's host. Each tool statement is a call of the served `McpServerTool`, through the same `FolderServices` seam, so it has the tool's own checks and refusals and the script's folder as `ToolFolder`. The whole run, nested runs included, is one `ModelStore.Batch`: all or nothing, one undo step, undone as `run_script`. `ScriptRun` holds the run's state: the served tools, one shared `ScriptSteps` (Core's new shared step counter, `ScriptInterpreter.Run(program, params, host, ScriptSteps)`), the created-mesh set and the statement count. Unknown and refused tools are found by walking the tree (`ToolCalls`) before each script runs. `run_script` has left `Refused`. `params` is a new optional object argument, and T-245's refusals apply before anything runs.

**Named results.** The least invasive way: the host sets `verbosity` to `full` on every call whose tool has a `verbosity` argument, unless the given value is malformed (then the tool refuses it as a direct call would). Verbosity changes only what a tool answers, never what it does to the model, so `let r = tool(...)` binds the full result whatever the statement passed, and no tool's code changed.

**The created-mesh set**, in one place, `ScriptRun.Created(Model)`: the meshes whose names were absent before the outer run began, or that a `define_mesh` in the run (nested runs included) made. T-247 builds ownership on this set. The 250,000-face budget is the live faces of that set, counted after each statement; passing it is `line L: the script passed its budget of 250,000 faces` and keeps nothing.

**Nesting.** A `run_script` statement is run by `Host.Nested` in the same batch, step counter and created set. Its path resolves against the calling script's folder. Depth is capped at 8 (`MaxNesting`); a cycle is found by full path and refused with the file names, `a.carvescript > b.carvescript > a.carvescript`. A nested error reads `line L1: run_script: inner.carvescript: line L2: ...`. `statements` counts every tool call: a nested `run_script` counts one and so does each call it made.

**The journal**, on the person's ruling of 2026-11-28, reversing T-233's inline rule. `ModelStore.Batch` journals the one call under way, so a run is one `run_script` entry with its path and params as given. If any push in the batch restarted the journal (`_batchRestarted`), the journal restarts at the `run_script` entry, so a `clear()` or a whole-model `open` anywhere in the script restarts it, not only at its start. `JournalEntry.Hash` (SHA-256, hex, fed by `JournalCall.Hash`) keeps the script's hash. A nested script's own hash is not journalled, so `save_script` warns only for the outer script.

**The checks that held T-233's rule, changed:**
- the five `RunScriptToolTests` lines marked `// T-246`;
- the `run_script` row of `JournalToolTests` (it expected the expanded statements), removed;
- `run_script` added to the reads pin (`["run_script"] = ["path"]`), so `save_script` writes its path relative;
- scenario-replay's `AtomicStage`: a good run now adds `run_script` to the journal, not its statements, and the refused-statement case `run_script(...)` became `undo()`.

**`save_script`** writes `run_script(path: ..., params: {...})` with the path relative to the exported file's folder. It appends `; warning: statement N runs <file>, which has changed|is gone since the run: ...` for each `run_script` entry whose script no longer matches its hash. Its description gained one sentence saying so. The `More:` line is unchanged.

**Core.** There is a `str` built-in: arity 1; a number becomes `ToString("R")` text, a bool `true`/`false`, a string comes back as it is, and a list, object or null is refused. `+` stays strict. **This is the filter's answer, for the person to confirm or overturn**, as are the earlier members' strict defaults that stand as built (a fn sees only its arguments; `param` first; `pi()`; two-argument `min`/`max`). D-8 *The language* records `str`, and so does the `scripts` topic.

**The sample**, `samples/stairs.carvescript`: `param steps = 8`, `param rise = 0.18`, `let going = 0.28`, `let width = 1.0`, a `corners` fn, a `for` loop, `#` comments, and one closed 6-face box per step named `step1`..`stepN`. The profile is in the x-y plane, so a side view is `+z`/`-z`. It is the worked example of `help {"topic":"scripts"}`. `RunScriptLanguageTests` runs it at the default and at 4 and 12 steps, checking counts and bounds, and runs the topic's examples as written.

**Text and pins.** The `scripts` topic was rewritten (the grammar summary, built-ins, budgets, nesting, the journal rule and the staircase). `HelpTool`'s topic summary now names the language. `run_script`'s description gained `params` and the staircase call (`StairsCall`) and is under 3,686 characters (`HelpToolTests` passes). No pin had to be re-taken: the tools/list SHA-256 pin was retired before this task (see `PartToolsListTests`), and no test pins the full text of the `run_script` description or the `scripts` topic. They assert parts of it, and those parts pass. No other pin or byte baseline moved.

**scenario-replay.** `run_script` moved from `NotModelChanging` to `ModelChanging`. `EveryToolStage`'s session now runs `inputs/nest/outer.carvescript` with `params: {face: 2}`, which runs `inner/inner.carvescript` (a path relative to the outer script) with `params: {"face": face}`. That `define_group`s a face of the plate, so the front frames do not change. The export-and-replay invariant now covers a nested run with params. scenario-gatehouse is unchanged. `tests.json`: `samples/stairs.carvescript` joins server-unit's inputs.

**README:** the `save_script` paragraph names the `run_script` line and the stale-script warning; the `run_script` paragraph says the journal gets the one call, a `clear()` or `open` in the script restarts it, and refusals come before anything runs; and a new paragraph covers params, the language in a few lines, the budgets, nesting, the staircase call and the sample.

**Break table** (what a test catches if it breaks):

| Broken | Caught by |
|---|---|
| a param default or override ignored, or an unknown or ill-typed param accepted | `A_bad_param_is_refused_before_anything_runs`, the staircase test (4 and 12 steps) |
| a named result at the statement's verbosity, not full | `A_named_result_is_the_full_one_whatever_verbosity_the_statement_passed` |
| the face budget off by one, counting meshes that existed before the run, or keeping a partial run | `The_face_budget_counts_the_runs_own_meshes_and_passing_it_keeps_nothing` |
| a nested path resolved against the working folder, or a budget per script, not per run | `A_nested_run_resolves_against_its_caller_and_shares_one_budget` |
| depth 9 allowed, depth 8 refused, or a cycle not named | `Scripts_nest_8_deep_and_not_9_and_a_cycle_is_refused_naming_the_chain` |
| statements journalled inline, no hash, or no restart on `clear()` | `A_run_journals_one_run_script_entry_...`, `RunScriptToolTests` (`// T-246`), scenario-replay `AtomicStage` |
| save_script's line absolute, or no stale warning | `Save_script_writes_the_run_script_line_relative_...` |
| a replay from `clear` not bit-exact (M-34 script, staircase, nested pair) | `Export_then_replay_from_clear_is_bit_exact`, scenario-replay `EveryToolStage` |
| a reserved word or built-in that is also a carve tool name | `No_carve_tool_is_a_reserved_word_or_a_built_in` |

Not checked: no frames were taken or opened. The spec has no capture, and the replay frames are compared only before against after inside the run. The break table maps each break to the test written for it; no break was injected to watch a test fail.
