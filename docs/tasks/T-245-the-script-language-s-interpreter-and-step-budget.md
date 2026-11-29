---
description: >-
  Scripts run with variables, loops, functions, named results and parameters under a fixed step budget, deterministically, in Carve.Core
---
# T-245 — The script language's interpreter and step budget

**Status:** In Progress

**Pri:** P1

**Milestone:** M-35

**Batch:** — (standalone)

**Depends on:** T-243

**Verify:** core-unit

**Perf:** skip: Carve declares no heavy suites

## Goal

`Carve.Core.Scripts` runs T-243's tree against a host that performs tool calls. The same script, parameters and host answers always make the same calls with the same argument text, under a fixed step budget, and every error names its line.

## Scope

- **The host**: an interface the interpreter calls for each tool statement, with the tool name, the arguments as JSON and the line. It answers either a result (JSON) or an error message. T-246 implements it over the served tools; the tests use a fake. The interpreter knows no tool names.
- **Values**: number (double), string, bool, null, list and object, all immutable.
  - `+` adds numbers, joins strings, and joins lists into a new list.
  - The built-in `push(list, v)` returns a new list with `v` appended (the person, 2026-11-28: lists are immutable).
  - Other built-ins: `len`, `sin`, `cos`, `sqrt`, `floor`, `round`, `min`, `max`, `abs`, `pi`.
  - A wrong-typed operand is an error naming the line and both types.
- **Numbers into tools**: a number literal keeps its raw text until arithmetic touches it, so an M-34 script's statements reach the host exactly as M-34's runner passed them. A computed number is written as .NET's shortest round-trip text (`"R"`). Division by zero and a non-finite result are errors naming the line.
- **Scope**: `let` is block-scoped. A name is declared once per block; an inner block may not shadow an outer name, which is an error. Reassigning a `param` is an error. A `fn` sees only its own arguments, its own `let`s, the params and the other `fn`s, never the caller's variables. A `fn` may not call a tool: that is an error naming the line. Recursion is allowed to depth 64 and refused past it, naming the line.
- **Named results**: `let r = tool(...)` binds the host's JSON result as a value; `r.faces[0]` reads it. A missing field is an error naming the line and the fields that exist.
- **Parameters**: the caller passes a name-to-value map. An unknown name is refused before anything runs. So is a value whose type differs from the default's (number, string or bool): that is this task's default, open to loosening.
- **The step budget** (the person: fixed, **1,000,000** steps, no argument): one step is one statement executed or one expression node evaluated; a tool call is one step plus its arguments. Passing the budget stops the run with `line L: the script passed its budget of 1,000,000 steps`. A `public const` holds the number, and a test pins it.
- **Determinism**: no clock, no `System.Random`, no culture-dependent formatting (`CoreIsEngineFreeTests` and the existing guards stay green).
- **Tests** (`unit`, with a fake host recording calls):
  - every M-34 sample and test script makes the same calls with the same argument text;
  - loops, `if`, functions and recursion, by example;
  - named results;
  - params: defaults, overrides and refusals;
  - the step budget, just under and over;
  - each error kind with its line;
  - the staircase sample's text (the milestone's sketch) run at steps 4, 8 and 12, with the boxes' corners checked.
  Add a break table in `### As built`.

## Notes

- **Design-heavy**: it decides the value model and the host API that T-246, M-36's part functions and possibly M-39 build on. Opus. Write the host interface and the public entry point in `### As built`.
- Reads T-243's `### As built` and D-8's *The language*. If the grammar needs a change, that is T-243's section: make it there in this task and say so.
- **Ask, don't land.** A rule neither this file, the milestone nor D-8 settles is refused in the strictest form and listed as a default open to loosening.
- Hand off at about 60 tool calls. Rebase (never merge) onto `origin/milestone/M-35`. Run `finish` from inside the worktree and leave the folder.

### As built

Ran on Opus 5.5. README: nothing needed to change. Nothing a user or agent reaches changed: `run_script` still runs `ScriptReader.Read`'s flat statements until T-246 moves it onto the interpreter.

**The host interface** (`src/Carve.Core/Scripts/ScriptHost.cs`):
- `IScriptHost.Call(ScriptStatement call) -> ScriptToolAnswer`. It reuses M-34's `ScriptStatement`: the tool name, the arguments in written order as `JsonElement`s (raw text kept), and the line. That is the shape `RunScriptTool.RunStatements` already consumes. It is called synchronously, one call at a time, because the store's batch lock is held on the calling thread.
- `ScriptToolAnswer(JsonElement Result, string? Error)`, built with `Ok(json)` or `Fail(message)`. An error stops the run as `line L: <message>`, the message passed through as given.
- `ScriptRunError(int Line, string Message)` prints `line L: message`. Line 0 is used only for an unknown param, which no line holds, and prints the message alone.

**The entry point** (`src/Carve.Core/Scripts/ScriptInterpreter.cs`): `ScriptInterpreter.Run(ScriptProgram program, IReadOnlyDictionary<string, JsonElement> parameters, IScriptHost host) -> (ScriptRunError? Error, int Steps)`. Also `public const int StepBudget = 1_000_000` (a test pins it) and `MaxDepth = 64`. Values are internal; nothing outside sees them.

**How values reach a tool.** A literal, a JSON result and a param value all keep their raw text until arithmetic touches them. A computed number is written with `ToString("R", InvariantCulture)`. Lists and objects are written with `", "` and `": "`, as `ScriptReader.Read` writes them, so an M-34 script's calls match `Read`'s statements text for text. That holds for the gatehouse sample and the shapes `RunScriptToolTests` runs.

**Steps.** These count as one step each: a statement; an expression node; each pass of a `for` (so an empty body cannot loop for free); and the `ToolCall` node of a `let r = tool(...)` (on top of the `let`). A tool statement is one step plus its arguments. A param that the caller overrides does not evaluate its default literal.

**For T-246.**
- The interpreter does not know whether a result is named, so the host should always answer at verbosity `full`.
- Refusing unknown tools before the run, and the 250,000-face budget, are left to the host and to T-246.
- No `str` built-in exists, and `"step" + i` is a type error, so the staircase cannot build `step<i>` names inside the language (see the open question below).

**Open question (not decided; the spec does not settle it).** The milestone's sample names each block `step<i>`, but `+` refuses a string and a number, and no built-in turns a number into text. The staircase test works around this with a list of 12 names. Either `+` should join a string and a number (as the number's JSON text), or a `str` built-in should be added. That is the person's call, and T-248's sample needs the answer.

**Defaults open to loosening** (strictest form):
- `for` bounds must be whole numbers.
- An index must be a whole number, and only a list may be indexed. A field may be read only on an object, and a repeated key read as a field is refused.
- `==` and `!=` take two values of the same type, and only numbers, strings, bools or null (no deep list or object compare).
- `<`, `<=`, `>` and `>=` take numbers only. `and`, `or`, `not` and `if` take bools only.
- `and`/`or` short-circuit: the right side is neither evaluated nor stepped once the left side decides.
- `len` takes a list or a string, a string counted in UTF-16 chars.
- `round` rounds half away from zero (`round(2.5) = 3`, `round(-2.5) = -3`).
- Depth 64 counts nested fn calls of any fn, not only self-recursion.
- A param override must have its default's JSON kind. The value is kept with its raw text (`12.0` reaches a tool as `12.0`).
- `sin`, `cos` and `sqrt` are .NET's `Math`. They are deterministic on one runtime and machine, not proven to give the same bits across platforms.

**Checked in the reader, not here** (T-243's): scope, shadowing, assigning a param, a fn seeing only its arguments (T-243's stricter default, not the params: the filter kept it), and a fn calling a tool. The interpreter keeps a guard of its own for the last one.

**Break table.** Faults were planted in `ScriptInterpreter.cs` one at a time and run against `~Scripts` by `artifacts/t245-break/breaks.py`:

| Fault planted | Caught by |
|---|---|
| a literal's raw text dropped | `A_literal_keeps_its_text...`, `An_M34_script...`, `Each_error_names_its_line`, the staircase |
| computed numbers as `G15`, not `R` | `A_literal_keeps_its_text...` |
| a `for` pass is no step | `The_step_budget_is_the_persons...` |
| the budget off by one | both budget tests |
| fn depth 65 | `Each_error_names_its_line` (`d(64)`) |
| a param's type unchecked | `A_bad_param_is_refused...` |
| an unknown param passes | `A_bad_param_is_refused...`, `A_script_with_no_params_refuses_any` |
| division by zero unchecked | `Each_error_names_its_line` |
| no short-circuit | `And_and_or_stop_once_the_left_side_decides` |
| a host error ignored | `A_host_error_stops_the_run_at_its_line` |
| a missing field names no fields | `A_named_result_binds_the_hosts_json` |
| an index past the end passes | `Each_error_names_its_line` |
| an object's spacing compact | `An_M34_script...` |
| a non-finite result passes | `Each_error_names_its_line` |
| round to even | `A_literal_keeps_its_text...` |
