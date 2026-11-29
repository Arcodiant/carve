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
