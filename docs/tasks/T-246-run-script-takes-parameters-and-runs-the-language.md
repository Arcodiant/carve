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

### Hand-off

Agent 1 ran on Opus 5.5 (`claude-opus-5-5`) and stopped at the 60-call checkpoint. Nothing is verified yet: `cairn task T-246 verify` has not been run.

**Done (committed):**
- Core: a `str` built-in (arity 1 in `ScriptReader.Builtins`; the interpreter writes a number as `ToString("R")`, a bool as `true`/`false`, returns a string as it is, and refuses a list, object or null). `+` stays strict. There is a shared step counter, `ScriptSteps`, and an overload `ScriptInterpreter.Run(program, params, host, ScriptSteps)`. Tests are in `ScriptInterpreterTests` (`Str_...`, `A_shared_step_counter...`, plus four error rows) and the built-in list in `ScriptLanguageTests`. Core `~Scripts` passes, 222 tests. D-8 *The language* records `str` (a *Built-ins* paragraph, the arity sentence, and "string + number is refused, use `str`" in *Defaults open to loosening*), marked as the filter's answer.
- `RunScriptTool` rewritten on the interpreter:
  - `ScriptRun` is the host's run state: the served tools, one `ScriptSteps`, the created-mesh set `Created(Model)` (names absent before the run, or made by a `define_mesh` in it) and `Statements`.
  - `Host` makes each call through the served `McpServerTool` (same `FolderServices` seam) at verbosity `full`. It adds or overrides `verbosity` only when the tool's schema has one and the given value is absent or valid.
  - After each call it checks the 250,000-face budget.
  - A `run_script` statement is run by `Host.Nested`, inside the same batch, step counter and created set. Depth is capped at 8 (`MaxNesting`), and a cycle is refused by full path with the file names in the message.
  - Unknown or refused tools are checked by walking the tree (`ToolCalls`) before each script runs.
  - `run_script` left `Refused`. A new `params` argument was added to the schema, and `path` is declared a read argument.
- Journal: `ModelStore.Batch` now journals the one call under way (run_script's own entry). It restarts the journal when any push in the batch restarted it (`_batchRestarted`), so a `clear()` anywhere in the script restarts it, not only one at the start. `JournalEntry` gained `Hash` (SHA-256, hex) and `JournalCall.Hash` feeds it.
- `save_script` appends `; warning: statement N runs <file>, which has changed|is gone since the run: ...` per stale `run_script` entry.
- `samples/stairs.carvescript` (steps 1..N named `step1`..`stepN`; the profile is in the x-y plane, so a side view is `+z`/`-z`).
- The `scripts` help topic was rewritten (`ScriptsTopic.Text`, with `Stairs`, `StairsDefault`, `StairsTwelve` consts). The run_script description was rewritten, with a `StairsCall` const.
- Tests: `RunScriptLanguageTests` (new, 14 cases) and the `RunScriptToolTests` and `JournalToolTests` changes for the journal ruling. All `~RunScript|~JournalTool|~ModelStore|~SaveScript` pass.

**Left:**
- `HelpTool.cs` line 41: the scripts topic summary still says "statement format".
- The `save_script` description: mention the run_script line and the stale warning.
- The README: params, the language in a few lines, the staircase call, nesting. The `RunScriptToolTests` README assertion still holds.
- scenario-replay:
  - `EveryToolStage`: move `run_script` from `NotModelChanging` to `ModelChanging`, and add a nested run (a script calling another) to the session before save A.
  - `AtomicStage`: line 42 expects `clear define_mesh move move extrude`, which is now `... move run_script`. Line 51 is a refused `run_script(...)` case, which is no longer refused; replace it with `undo()`.
  - `BreaksStage` and `NumbersPathsStage` may need a look.
- Run the full server-unit suite. Expect the tools/list digest pin, the run_script description pin, the help topic pin, `HelpToolTests`' description-length check and `VerbosityToolTests` rows to move. Re-take only the tools/list digest, the run_script description and the scripts topic text, name each in `### As built`, and ask about any other pin.
- Then `verify`, the break table, `### As built` (it must name the changed checks: the five `RunScriptToolTests` lines marked `// T-246`, the `JournalToolTests` run_script row removed, and run_script added to the reads pin), `cairn lint` and `finish`.

**Open, for As built:**
- Nested error text is `line L1: run_script: inner.carvescript: line L2: ...`.
- `statements` counts every tool call, a nested run_script and each call it made counting one each.
- A nested script's own hash is not journalled, so save_script warns only for the outer script.
- No frames have been taken. T-246's spec has no capture.
