---
description: >-
  A script declares part functions, whose bodies call tools and may place children, and places what they return with place; calls are keyed by function and arguments
---
# T-288 — Part functions in the script language

**Status:** In Progress

**Pri:** P1

**Milestone:** M-36

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit

## Goal

The language in `Carve.Core.Scripts` reads and runs part functions: a `part` declaration whose body calls tools, and a
`place` statement that places what one call returns. Each call carries a key that is equal exactly when its function
and arguments are, by value.

## Scope

- **Grammar** (D-8's EBNF gains these rules, and `part` becomes a reserved word):
  ```
  partdecl = "part" name "(" [ pparam { "," pparam } ] ")" block ;       (* top level *)
  pparam   = name [ "=" ( number | string | "true" | "false" ) ] ;        (* defaults after every plain one *)
  place    = "place" "(" name ":" expr { "," name ":" expr } ")" ;        (* a statement; part: is required *)
  ```
  - A part call `window(1.2, 1.4)` is positional. Missing trailing arguments take their defaults.
  - A part call is a *part value*. It may stand only as `place`'s `part:` or as a `let`'s whole value, and nothing
    else may be done with it (no arithmetic, no tool argument, no `==`).
  - The body may hold any statement a script may, tool calls and `place` included, but no `param`, `fn` or `part`. It
    sees its arguments, the `fn`s, the `part`s and the built-ins, and no `param`. It has no `return`: what it builds
    is the part.
  - A part that places itself, directly or through others, is refused at read.
- **Interpreter.** `place` and the body of the part it names go to the host, through a new member of `IScriptHost`.
  - The host receives the placement's other arguments as JSON values (as a tool call's are now), the part's function
    name, its arguments, and its **call key**, plus a way to run the body against a host of its choosing: the body is
    built in a scratch model at the origin, which the server provides (T-290).
  - A `place` inside a body goes to the body's host, so children nest.
  - Steps and budgets count as now, across bodies.
- **The call key** is SHA-256 over two things:
  - the canonical text of the part's declaration and of every `fn` and `part` it reaches;
  - its arguments by value: numbers as shortest round-trip text, so `1.20` and `1.2` are equal.

  It is stable across runs, machines and whitespace or comment edits outside those declarations. Document its exact
  input.
- **Tests** in `tests/Carve.Core.Tests/Scripts/`:
  - every read refusal with its line and column;
  - defaults;
  - a fake host recording the order of placements and nested placements;
  - keys equal and unequal across a table of edits (an argument, a called `fn`'s body, a comment, whitespace).
- **D-8** *The language*: the new grammar rules, the reserved word, the part value's limits and the key's input, under
  the person's rulings below.

## Notes

- **Ruled by the person (2026-12-02):**
  - a `part` block whose body builds at the origin, and a script-only `place(part: ..., name:, parent:, translation:,
    rotation:, scale:, ...)`. The first placement owns the geometry, and each later call with equal arguments (equal
    by value) is an instance of it. `place` is the one statement that is not an MCP tool;
  - a call may be a subtree: a body may `place` children;
  - children are named `placement/child`;
  - a mirrored placement is refused.
- Engine-free: no server type crosses into Core. The host interface is this task's public API; write its shape down in
  `### As built` for T-290 and T-291. Design-heavy: plan an Opus member and room for a second agent (M-35's lesson).
- Defaults open to loosening, refused in the strictest form because nothing settles them: a part value only in
  `place` or `let`; no `param` in a body; self-placement refused at read; defaults only as literals. Anything else the
  spec does not settle goes back to the person.
- What `place`'s other arguments mean (`uv_offset`, `keep`, `moves`) is T-290's. This task passes them through.

### As built

Built by Claude Opus 5.5.

- **Reader** (`ScriptReader`, `ScriptSyntax`): `part` is reserved. New nodes `PartStatement` (parameters as name and
  optional literal default, `Required`), `PlaceStatement` (named arguments in order, `part:` among them) and `PartCall`
  (positional). `place` is recognised as a statement when `place` is followed by `(`; it is not reserved, so a let or fn
  may still be called `place`. Every refusal in the Scope has a test with its line and column (`ScriptPartTests`).
- **Interpreter**: a part call evaluates to a part value whose arguments are made canonical (raw text dropped, `-0` as
  `0`), so the body sees exactly what the key covers and a body is a function of its key. A `place` evaluates its
  arguments in the order written, computes the key and calls the host; a body runs in its own `Runner` that shares the
  run's fns, parts and `ScriptSteps`.
- **Host shape, for T-290 and T-291** (`src/Carve.Core/Scripts/ScriptHost.cs`):
  ```csharp
  // IScriptHost gains, with a default that refuses ("this runner places no parts"), so the server builds unchanged:
  string? Place(ScriptPlacement placement);   // null = placed; a message = stop at the place's line

  public sealed record ScriptPlacement(
      string Part,                                        // the part function's name
      IReadOnlyList<JsonElement> PartArguments,           // by value, defaults filled, in declared order
      string Key,                                         // lower-case hex SHA-256 call key
      IReadOnlyList<(string Name, JsonElement Value)> Arguments, // place's others, part: left out, as written
      int Line,
      Func<IScriptHost, ScriptRunError?> Build);          // runs the body against the host given; null or the body's error
  ```
  `Build` may be called any number of times or none, only inside `Place`. A body that fails stops the run at the body's
  own line whatever `Place` returns; an error `Place` returns otherwise stops it at the `place`'s line. An instance (a
  key already placed) or a rerun's unchanged part (T-291) simply does not call `Build`, and takes no steps for it.
- **The key's input** is in D-8 *The language*: length-prefixed `decl N` / `arg N` items rather than a JSON wrapper, so
  the input does not depend on a JSON encoder's escaping. `The_key_is_pinned_across_runs_and_machines` pins a key worked
  by hand from D-8's description (in Python), not from the code.
- **Choices the spec did not settle, taken in the strictest form** (listed in D-8 as defaults open to loosening): no part
  is called before its declaration (as fns), which makes self-placement through others impossible, so the read check is
  the direct one; a let holding a part may not be reassigned; `place` and part calls stand in no fn; a part's other
  arguments' object keys keep their written order in the key. Part nesting has no depth limit of its own: parts cannot
  recurse, and the interpreter's stack backstop holds.
- **Docs**: D-8 *The language* gains the grammar rules, the reserved word, the part value's limits, the host's role and
  the key's exact input. The user docs need nothing yet: a `place` in `run_script` is refused by the default host until
  T-290 implements it, and T-290 documents part functions in `guide/scripts.md` and the `scripts` help topic when they
  work. The one reachable change now is `part` as a reserved word.
