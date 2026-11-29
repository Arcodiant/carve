---
description: >-
  Carve.Core.Scripts reads M-35's language, a superset of M-34's statement format, into a tree, with line- and column-accurate errors
---
# T-243 — The script language's parser

**Status:** In Progress

**Pri:** P1

**Milestone:** M-35

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit

**Perf:** skip: Carve declares no heavy suites

## Goal

`Carve.Core.Scripts` reads a `.carvescript` written in M-35's language into a syntax tree, each node carrying its line and column. Every file M-34's `ScriptReader` accepts still reads, to the same statements, and every file it refuses is still refused.

## Scope

- **The language** (the person, 2026-11-28: our own, a superset of M-34's statement format; see the milestone's *Decided at planning*). On top of `tool(name: <value>, ...)`:
  - `#` comments to the end of the line (not inside a string).
  - `param name = <literal>`: top level only, a number, string or bool literal, each name once.
  - `let name = <expr>`, and `name = <expr>` reassigning a `let` (a `param` may not be reassigned; that refusal may sit here or in T-245, say which).
  - `let name = tool(name: ...)`: a **named result**. A tool call is a call with named arguments, or `tool()` with no arguments that names no `fn` or built-in.
  - `for i in <expr>..<expr> { ... }` (the upper bound is exclusive), `if <expr> { ... } else { ... }` (with `else if`), and `fn name(a, b) { ... return <expr> }`.
  - Expressions: numbers, JSON strings, `true`, `false`, `null`, lists `[...]`, objects `{"key": <expr>}`, identifiers, `.field`, `[index]`, positional calls `f(x, y)` to a `fn` or a built-in, `+ - * / %`, comparisons, `and`, `or`, `not`, unary minus, and parentheses, with the usual precedence (write the table down).
  - A call may not mix named and positional arguments.
- **What M-34 settled still holds.** Statements are separated by newlines and two never share a line. A newline may stand inside brackets and parentheses. A trailing comma is refused, as is a newline between a name and its `(`. Tool and argument names are `[a-z_][a-z0-9_]*`. A number literal keeps its raw text in the tree, so T-245 can pass it on unchanged. A JSON value is an expression, so every M-34 argument still reads.
- **Reserved words**: `let param for in if else fn return true false null and or not`. None of them is a carve tool; a test holds that against `CarveServer`'s tool names only if Core can see them without a reference, otherwise T-246 adds it.
- **Errors**: `line L, column C: <what was expected, what was found>`, M-34's form. The first error stops the read; there is no recovery.
- **One reader.** Either `ScriptReader` grows into this parser, or a new `ScriptParser` replaces it and `ScriptReader` is removed. Do not leave two readers of the format that can disagree. `ScriptWriter` is unchanged, so `save_script`'s output is unchanged.
- **Tests** (`tests/Carve.Core.Tests/Scripts/`, `unit`): every existing `ScriptReaderTests` case passes against the parser (moved, not weakened); `samples/gatehouse.carvescript` reads to the same statements as before; each new form, nested; precedence by example; each error's line and column, including one inside a multi-line statement and one after a comment; `#` inside a string; reserved words refused as names; mixed arguments refused. Add a break table in `### As built`: plant faults in the parser, one at a time, and say which test catches each.

## Notes

- **Design-heavy, and it decides a format** that T-245, T-246, M-36 and M-39 build on. Run it on Opus. Write the grammar (EBNF or equivalent) and the precedence table into D-8's *The language* section. Set that section to **Settled · Rule** and quote the person's ruling of 2026-11-28. T-243 owns D-8's *The language* and *The statement format* sections in this milestone; no other member edits them.
- Write the tree's public types in `### As built` for T-245.
- **Ask, don't land.** A rule this file and the milestone do not settle (for example, whether `param` may follow other statements) is refused in the strictest form and listed in `### As built` as a default open to loosening, as M-34's members did. Loosening an existing reader test goes back to the person.
- Runs beside T-244, which works in `Model.cs` and `CarveFile.cs`. Stay inside `src/Carve.Core/Scripts/`, `tests/Carve.Core.Tests/Scripts/` and D-8.
- Hand off at about 60 tool calls. Rebase (never merge) onto `origin/milestone/M-35`. Run `finish` from inside the worktree and leave the folder.
