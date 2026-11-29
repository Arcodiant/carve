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
