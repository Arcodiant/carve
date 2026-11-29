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

### As built

Ran on Opus 5.5. README: nothing needed to change (no tool or argument changed; `run_script` still runs only tool calls with JSON values, and the README states no comment rule).

**One reader.** `ScriptReader` grew into the parser; there is no second reader. `ScriptReader.Parse(text)` gives the tree or the first error. `ScriptReader.Read(text)` (kept for `RunScriptTool`, `SaveScriptTool`'s tests and the acceptance tests) is `Parse` followed by flattening to M-34's `CarveScript`: every top-level statement must be a `ToolStatement` whose values are JSON literals. Anything else is refused at its node with `this build runs only tool calls whose values are JSON, not a let` (or `..., and the value of 'a' is not`), so until T-245 lands, `run_script` refuses the new forms by line and column. A flattened value's JSON is rebuilt from the tree, so numbers and strings keep their raw text, but whitespace inside a list or object becomes `", "` / `": "` (`[5, 9]` stays `[5, 9]`, and `[5,9]` reads as `[5, 9]`). Consumers re-serialise compactly, so nothing downstream changes. `ScriptWriter`, `ScriptStatement` and `CarveScript` are unchanged.

**The tree's public types** (`src/Carve.Core/Scripts/ScriptSyntax.cs`, for T-245). Every node is a record ending `int Line, int Column`, 1-based, the column counted in chars:
- `ScriptNode(Line, Column)`, `ScriptProgram(IReadOnlyList<SyntaxStatement> Statements)`.
- Statements (`SyntaxStatement : ScriptNode`):
  - `ToolStatement(ToolCall Call)`;
  - `ParamStatement(string Name, ScriptExpression Value, ...)`, the value a `NumberLiteral`, `StringLiteral` or `BoolLiteral`;
  - `LetStatement(string Name, ScriptExpression Value, ...)`, whose value may be a `ToolCall`, a named result;
  - `AssignStatement(string Name, ScriptExpression Value, ...)`;
  - `ForStatement(string Variable, ScriptExpression From, ScriptExpression To, IReadOnlyList<SyntaxStatement> Body, ...)`;
  - `IfStatement(ScriptExpression Condition, IReadOnlyList<SyntaxStatement> Then, IReadOnlyList<SyntaxStatement> Else, ...)`, where `else if` is an `Else` of one `IfStatement`;
  - `FnStatement(string Name, IReadOnlyList<string> Parameters, IReadOnlyList<SyntaxStatement> Body, ScriptExpression Return, ...)`.
- Expressions (`ScriptExpression : ScriptNode`):
  - `NumberLiteral(string Raw)`, where a `-` written against the digits is part of `Raw`, so `-2` is a literal and `- 2` is a `UnaryExpression`;
  - `StringLiteral(string Raw, string Value)`, `BoolLiteral(bool Value)`, `NullLiteral`;
  - `ListExpression(IReadOnlyList<ScriptExpression> Items)`, `ObjectExpression(IReadOnlyList<(StringLiteral Key, ScriptExpression Value)> Fields)`;
  - `NameExpression(string Name)`, `FieldExpression(ScriptExpression Target, string Field)`, `IndexExpression(ScriptExpression Target, ScriptExpression Index)`;
  - `CallExpression(string Function, IReadOnlyList<ScriptExpression> Arguments)`, positional, to a `fn` or built-in, arity already checked;
  - `UnaryExpression(string Operator, ScriptExpression Operand)`, `"-"` or `"not"`;
  - `BinaryExpression(string Operator, ScriptExpression Left, ScriptExpression Right)`, one of `+ - * / % == != < <= > >= and or`, placed at its left operand;
  - `ToolCall(string Tool, IReadOnlyList<(string Name, ScriptExpression Value)> Arguments)`.
- `ScriptReader.Reserved` (the 14 words) and `ScriptReader.Builtins` (name to arity: `len sin cos sqrt floor round abs` 1, `min max push` 2, `pi` 0) are public.

The grammar, the precedence table, what the reader checks and the defaults are in D-8's *The language*. That section is now **Settled · Rule** and quotes the ruling. *The statement format* is Settled and says it is now the language's subset.

**Settled here, as the spec allowed.**
- A `param` that is reassigned is refused here, in T-243: `'n' is a param, which may not be reassigned`. Loop variables and fn arguments are refused the same way.
- Names resolve at read. A use of a name not in scope is refused at its first character, so `f(a: [tru])` is still refused, as M-34 refused it, though now as a name rather than as bad JSON.
- A tool call stands only as a statement or as a `let`'s whole value, so M-34's refusal of `f(a: g(b: 1))` holds.
- Whether `f(...)` is a tool call is settled by the name: a `fn` declared above or a built-in is called positionally, and anything else is a tool. So `foo(1)`, with `foo` neither, is refused as `'1' is not an argument name`.

**Defaults open to loosening** (strictest form; the list is also in D-8):
- `param` before every other statement.
- A fn sees only its arguments, fns and built-ins: no `param`, no top-level `let`.
- A fn's `return` is its last and only one.
- A fn is declared before it is called. Recursion is allowed.
- A named result is a new `let`, never an assignment.
- `pi()` is called.
- `min`/`max` take exactly two arguments.
- `{` ends its line and `}` stands on its own.
- `else` is on the `}` line.
- No space before `.` or `[`.
- No shadowing.
- Comparisons do not chain.
- A reserved word may not be a field name.
- Nesting stops at 64 (as M-34's JSON reader).

**One rule read looser than strict, because of the Goal: a reserved word may name a tool's *argument*** (`f(null: 1)`). M-34 read it, and `ScriptWriterTests` writes `null: 1, true: ..., false: ...`, so refusing it would refuse a file M-34 accepted. It is unambiguous (`name:`). Tool, `let`, `param`, `fn`, fn-argument, loop-variable and field names refuse reserved words.

**What changed in the existing `ScriptReaderTests`.** The cases were moved, not weakened: every one is still refused, at the same line and column except `tru`.
- `clear()\n#note` and `﻿#` now read. `#` is a comment by the person's ruling of 2026-11-28, which loosens these two refusals. Both cases now plant `@` instead and are refused at the same place. This is the one loosening, and it is the ruling's, not mine. It also makes the M-34 Goal's "every file it refuses is still refused" untrue for files with a `#` outside a string.
- The JSON reader's messages are now the expression reader's, at the same place:
  - `[1, 2,]`: `expected a value after ',' in the list: a trailing comma is not allowed`, column 12;
  - `3x`: `the number '3' is followed by 'x': ...`, column 6;
  - `'x'` and an empty value: `expected a value for 'b'` instead of `a JSON value`.
- `tru` is now refused at its first character, column 3 rather than column 6, as a name not in scope.
- `expected a tool name` at the start of a statement is now `expected a statement`.

**The carve tool names against the reserved words.** Core cannot see `CarveServer`'s tool names without a reference, so T-246 adds that test. I checked the served list by eye: no carve tool or argument name I could see is a reserved word or a built-in.

**Left for T-246 / T-245.** `src/Carve.Server/ScriptsTopic.cs` (`help {"topic":"scripts"}`) still says "there are no comments, variables or loops". `#` comments now read through `run_script`, so that sentence is already wrong. I did not touch it, because it is outside this member's folders.

**Break table.** Faults were planted in `ScriptReader.cs` one at a time, each run against `tests/Carve.Core.Tests` `~Scripts`, by `artifacts/t243-break/breaks.py`:

| Fault planted | Caught by |
|---|---|
| `-` right-associative | `Operators_bind_by_the_precedence_table` |
| `#` is no comment | `A_comment_runs_to_the_end_of_the_line...`, `ScriptLanguageTests` errors |
| a newline inside brackets ends a statement | 11 methods, including the gatehouse digest, `ScriptReaderTests` and `ScriptWriterTests` |
| an error at a CRLF placed at its `\n` | `ScriptReaderTests` errors (`f\r\n(a: 1)`) |
| the column 0-based | 6 methods across both reader test classes |
| a fn's scope sees outside it | `ScriptLanguageTests` errors (`param n` inside `fn f`) |
| a `param` may be reassigned | `ScriptLanguageTests` errors |
| mixed named and positional arguments pass | `ScriptLanguageTests` errors |
| `for` not reserved | `ScriptLanguageTests` errors, `The_reserved_words_and_built_ins_are_the_rulings` |
| a trailing comma in a list passes | both classes' errors |
| a number's `-` dropped from its raw text | 7 methods, including the gatehouse digest and `ScriptWriterTests` |
| a fn may call a tool | `ScriptLanguageTests` errors |
| comparisons chain | `ScriptLanguageTests` errors |
| nesting stops at 65, not 64 | `Nesting_stops_at_64_as_the_json_reader_did` |
| shadowing passes | `ScriptLanguageTests` errors |
| a tool call inside an expression | `ScriptLanguageTests` errors |

The gatehouse digest (14 statements, SHA-256 of each statement's line, tool and compact-JSON arguments) was taken with M-34's reader before the change, and the new reader matches it.
