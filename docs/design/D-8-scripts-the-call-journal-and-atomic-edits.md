---
description: >-
  A session's calls recorded and exported as a script, scripts with parameters and part functions that rebuild a model on each run, and an atomic edit layer under the mesh operations
---
# D-8 — Scripts, the call journal and atomic edits

**Status:** Reserved

**Raised by:** discussion session with the project owner, 2026-11-22, on the stone-room project's feature request of the same date (`feature-request-carve-patina.md` in that project's repo), and on T-71's earlier discussion of a stack language over mesh primitives.

**Default firmness:** Leaning · Rule

## Intent

An agent builds a model from a program it can run again: change a number, run, look. Today it can only do that outside Carve. Two projects have now written their `.carve` files from a script of their own:

- fps-arms (2026-11-15) built a rigged pair of arms and four tools from script-written files.
- stone-room (2026-11-22) built a textured room from a 300-line Python script, because "four beams at these x positions" was far easier there than through the edit tools. Its script had to get winding and UVs right by hand, and Carve could check nothing until the file was loaded.

The same request asks for functions that return parts (a beam bay, a hinge, a window sized to its opening), written once and placed many times.

This doc covers four layers, each usable without the next:

1. **A call journal**: what a session did, kept as data, exported as a script and run again.
2. **Scripts**: variables, loops and call-time parameters over the same statements.
3. **Part functions**: pure functions that return parts, placed as instances.
4. **Atomic edits**: a small set of kernel operations that every mesh edit is made of, and, if they hold, a way for a consumer to write an operation Carve does not have yet.

Milestones planned against this doc: [M-34](../milestones/M-34-say-it-again.md), [M-35](../milestones/M-35-a-model-from-a-script.md), [M-36](../milestones/M-36-parts-written-once.md) and [M-39](../milestones/M-39-atomic-edits.md). [M-37](../milestones/M-37-real-sizes.md) and [M-38](../milestones/M-38-light-and-glass.md) come from the same request and stand apart from it.

## Decision

### A call journal beside the undo history

The server keeps each successful, model-changing call with its arguments, beside the snapshot the undo history already keeps. `undo` removes the journal entry with its step, so an abandoned attempt is not in the script. Read-only calls (`select`, `get_mesh`, `render`, `check`) are not replayed.

The undo history cannot be exported as it stands: `ModelStore` keeps whole-model snapshots and each step's tool name, with no arguments, and stops at 100 steps. The journal is not capped at 100; only the snapshots are.

A session that began with `open` exports as "open this file, then these steps".

**Alternatives:** no journal, with scripts written from nothing; a journal the agent turns on.
**Would change if:** exported scripts are too literal to be worth editing, and agents write scripts from nothing instead.

### An exported script replays to the same model

**Certainty:** Leaning · **Strictness:** Invariant

Running a script exported from a session, on an empty model, gives a model equal to the session's, bit for bit. This is what makes the script format trustworthy, and it is the first test of the language.

**Alternatives:** equal by content within a tolerance.
**Would change if:** a tool turns out to depend on something outside its arguments and the model (none is known; `Carve.Core` has no clock and no `System.Random`).
**Enforced by:** not written yet. M-34 adds a replay test over every scenario's `run.json`.

As built (T-247, M-35): a run records what its own statements make, so a replay of an exported script would record the session's hand-made meshes under the replay script's path, which the session's record never held. `save_script` therefore ends the script with one `detach(meshes: [...])` naming every live mesh no run recorded, in the model's order, and writes none when there is none, so a session with no hand-made mesh exports as before. A replay's recording then does not change the record: the same model and the same `generated`, byte for byte. A `detach` inside a run may name a mesh the run already freed, and the run may still change a mesh it freed, so a session that detached a generated mesh and then edited it replays too. This is Waystone's filter's answer (2026-11-29), not yet the person's. The closing `detach` leaves out a hand-made mesh the script's own whole-model `open` brings in and no later call changed, since the replay's `open` brings it in hand-made and `detach` would refuse it; one a later call changed is still named, as in the replay that call is the run's and the run records it (RV-114 server F1; Waystone's filter's answer, 2026-11-29, narrowed to untouched meshes, not yet the person's).

### A script's statements are the tools

A statement in a script is a tool call with named arguments, the same names and the same refusals as over MCP. There is one vocabulary to describe and test, and a script gains a tool the day the tool exists. Generators (M-10's primitives, M-36's wall, prism and sweep) are tools as well, so they are available both ways.

A script runs as one undo step. An error names the script's line and leaves the model as it was. The result is counts and bounds for each mesh or part, with warnings folded as [M-23](../milestones/M-23-quiet-on-dense-meshes.md) folds them, never the geometry.

**Alternatives:** a separate scene-description format with its own primitives, as the request first put it.
**Would change if:** the tools' argument shapes read badly in a script and a second, script-only vocabulary is clearly shorter.

### The language

**Certainty:** Settled · **Strictness:** Rule

The person ruled it at M-35's planning, 2026-11-28: *"our own, a superset of M-34's statement format, run by a tree-walking interpreter in `Carve.Core.Scripts`, with no dependency. Every existing `.carvescript` stays valid, and `save_script`'s format is unchanged."* The syntax ruled with it: `#` comments, `param name = literal`, block-scoped `let` (a `let` may be reassigned, a `param` may not), `for i in a..b { }` (b exclusive), `if` / `else`, `fn name(args) { ... return expr }` (a fn may not call a tool), numbers as doubles with `+ - * / %`, comparisons and `and`/`or`/`not`, `+` joining strings and lists, immutable lists, the built-ins `len sin cos sqrt floor round min max abs pi` (and `push(list, v)`), a named result `let r = extrude(...)`, and a literal keeping its raw text. `ScriptReader.Parse` (T-243) reads it into a tree; T-245 runs the tree.

**The grammar** (EBNF; `{ x }` is zero or more, `[ x ]` optional; `NL` a newline). Between any two tokens may stand spaces, tabs and a `#` comment (to the end of the line, not inside a string); a newline may stand between tokens only inside `( )`, `[ ]` and an object's `{ }`. Elsewhere a newline ends a statement, and two statements never share a line.

```
script     = { NL } [ statement { NL { NL } statement } ] { NL } ;
statement  = param | let | assign | for | if | fn | partdecl | place | toolcall ;
param      = "param" name "=" ( number | string | "true" | "false" ) ;       (* top level, before every other statement *)
let        = "let" name "=" ( toolcall | partcall | expr ) ;                  (* a toolcall here is a named result *)
assign     = name "=" expr ;                                                  (* name is a let in scope *)
for        = "for" name "in" expr ".." expr block ;                           (* the end is exclusive *)
if         = "if" expr block [ "else" ( if | block ) ] ;                      (* "else" on the line of the "}" *)
fn         = "fn" name "(" [ name { "," name } ] ")" "{" NL { statement NL } "return" expr NL "}" ;   (* top level *)
partdecl   = "part" name "(" [ pparam { "," pparam } ] ")" block ;           (* top level *)
pparam     = name [ "=" ( number | string | "true" | "false" ) ] ;            (* defaults after every plain one *)
place      = "place" "(" name ":" expr { "," name ":" expr } ")" ;          (* a statement; part: is required *)
partcall   = name "(" [ expr { "," expr } ] ")" ;                            (* name is a part declared above *)
block      = "{" NL { statement NL } "}" ;                                    (* "{" ends its line, "}" stands on its own *)
toolcall   = name "(" [ name ":" expr { "," name ":" expr } ] ")" ;          (* name is no fn or built-in; no NL before "(" *)

expr       = and { "or" and } ;
and        = not { "and" not } ;
not        = "not" not | comparison ;
comparison = sum [ ( "==" | "!=" | "<" | "<=" | ">" | ">=" ) sum ] ;         (* does not chain *)
sum        = product { ( "+" | "-" ) product } ;
product    = unary { ( "*" | "/" | "%" ) unary } ;
unary      = "-" unary | postfix ;
postfix    = primary { "." ( name | "part" ) | "[" expr "]" } ;                            (* no space before "." or "[" *)
primary    = number | string | "true" | "false" | "null" | list | object
           | name | name "(" [ expr { "," expr } ] ")" | "(" expr ")" ;       (* the call: a fn or built-in *)
list       = "[" [ expr { "," expr } ] "]" ;
object     = "{" [ string ":" expr { "," string ":" expr } ] "}" ;
name       = [a-z_][a-z0-9_]* , not a reserved word ;
number     = a JSON number (RFC 8259), its raw text kept; a "-" written against its digits is its own ;
string     = a JSON string (RFC 8259), on one line ;
```

No trailing comma anywhere. A call's arguments are all named (a tool) or all positional (a `fn` or built-in): whether `f(...)` is a tool call is settled by the name, a `fn` declared above or a built-in being called positionally, anything else being a tool. **Reserved words:** `let param for in if else fn return true false null and or not part` (`part` from T-288); none may be a `param`, `let`, loop variable, `fn`, fn argument, field or tool name, though one may name a tool's argument (`name:` is unambiguous, and M-34 read it), and `part` may name a field after `.` (`r.part`, define_part's result; RV-157 W1). No name may be a built-in either.

**Precedence**, tightest first (a row binds before the rows below it; every binary row is left-associative except comparison, which does not chain):

| Row | Operators | Example |
|---|---|---|
| 1 | postfix `.field`, `[index]`, call `f(...)` | `a.f[0]` is `(a.f)[0]` |
| 2 | unary `-` | `-a * b` is `(-a) * b` |
| 3 | `*` `/` `%` | `a % b * 2` is `(a % b) * 2` |
| 4 | `+` `-` | `1 + 2 * 3` is `1 + (2 * 3)` |
| 5 | `==` `!=` `<` `<=` `>` `>=` | `a < b + 1` is `a < (b + 1)`; `a < b < c` is refused |
| 6 | `not` | `not a == b` is `not (a == b)` |
| 7 | `and` | `not a and b` is `(not a) and b` |
| 8 | `or` | `a or b and c` is `a or (b and c)` |

**Checked at read** (the first error stops the read, `line L, column C: <what was expected, what was found>`): a name used is in scope (block-scoped, declared before use, no shadowing); a `param` is never assigned and a loop variable or fn argument neither; a fn is called with its own number of arguments, a built-in with its (`pi()` takes none, `min`, `max` and `push` two, the rest one, `str` among them); a tool call stands only as a statement or a `let`'s whole value, and never in a fn; nesting stops at 64. The interpreter's are the rest: types, values, the budget.

**Part functions** (T-288, under the person's rulings at M-36's planning, 2026-12-02). `part window(w, h = 1.4) { ... }` declares a part function at the top level; its body builds the part at the origin. The body may hold any statement but `param`, `fn` and `part`, tool calls and `place` included; it sees its arguments, the fns, the parts declared above it and the built-ins, and no `param`; it has no `return`, since what it builds is the part. A default is a number, string or bool literal, and every argument with one follows every argument without. A call `window(1.2)` is positional, a missing trailing argument taking its default, and its value is a *part value*: it stands only as `place`'s `part:` or as a `let`'s whole value, and nothing else is done with it (no arithmetic, no tool argument, no `==`, no reassigning the let). `place(part: window(1.2), name: "window_north", ...)` is the one statement that is not an MCP tool: it stands at the top level or in a part's body, never in a fn, and a fn calls no part either. A part that places itself is refused at read; since a part is declared before it is called, no part can place itself through others. The interpreter gives each `place` to its host (`IScriptHost.Place`): the part's name, its arguments by value, its call key, `place`'s other arguments as JSON values as a tool's are, and a way to run the body against a host of the host's choosing (a scratch model at the origin); a `place` in a body goes to the body's host, so children nest. A body the host does not build runs nothing; one it builds counts against the run's steps and budgets. What `place`'s other arguments mean (`name`, `parent`, `translation`, `rotation`, `scale`, `uv_offset`, `keep`, `moves`, the refusal of a mirror) is the host's (T-290). Defaults open to loosening (T-288, refused in the strictest form because nothing settles them): a part value only in `place` or a `let`; no `param` in a body; self-placement refused at read; a default only as a literal; no part declared or called before its declaration; a let holding a part never reassigned; `place` in no fn.

**The call key** of a part call is the lower-case hex SHA-256 of a UTF-8 text made of items, each `decl N` or `arg N`, a newline, then N bytes of UTF-8. The `decl` items come first: the canonical text of the part's declaration, then that of every fn and part it reaches (by a call in its body, and in theirs), in ordinal order of name. The `arg` items follow, one per declared argument in order, a missing one as its default: its JSON as the host receives it, which is its value's (a number as its shortest round-trip text, so `1.20`, `12e-1` and `1.2` are one, and `-0` is `0`; a string, and an object's key, as its decoded value between `"`, with `"` and `\` each after a `\`, each character below U+0020 as `\u00xx` in lower-case hex, and every other character as itself, so `"é😀<"` is written as it reads: the interpreter's own escaping, no JSON encoder's; a list or object item by item, keys in the order written). An argument the key cannot hold exactly is refused at the part call's line, `line L:`: a number that is not finite (`1e400`, as a literal, a default or a param), and a string holding a lone surrogate, which has no UTF-8. The canonical text is the declaration's tree printed back: no comment, no line or column; one statement per line, unindented; `{` ending the line that opens a block and `}` on its own (`} else {`, `} else if c {`); one space each side of `=` and a binary operator, `, ` between items and `: ` after a name or key; every unary and binary operation in parentheses (`((-x) + (2 * x))`); every literal as its raw text. So a key is equal across runs, machines, and edits of whitespace or comments, or of anything outside the declarations it covers, and changes with an argument, a default, the part's body or a body it reaches. `ScriptPartTests` pins a worked key.

**Budgets**, fixed, with no argument to change them; passing one is refused, naming the budget and the line, and keeps nothing: 1,000,000 steps and 250,000 faces (those of the meshes the run created), as M-35 ruled them, and the value cap, 1,000,000 characters in a string and 1,000,000 items in a list. The cap is the person's ruling on RV-114 (Core F4), 2026-11-29: *"cap value size. A fixed cap on a string's length and on a list's length (about 1,000,000 characters / elements), refused at the line like the other budgets, keeping nothing — a third fixed budget with no argument to change it."* The value a tool is given is held to 64 deep, where a tool's JSON reader stops, and to 100,000,000 characters of JSON (RV-114's answer: a list holding itself twice over doubles its JSON each pass with no list past the cap). The figure is the person's ruling on RV-116 F3, 2026-11-30: *raise it*, to a cap large enough for any mesh the face budget and the string and list caps allow. The largest such argument is a vertex list at the list cap, 1,000,000 vertices (250,000 quads with no shared corner), each `[x, y, z]` of three computed numbers at most 24 characters long as shortest round-trip text (`-1.2345678901234567E-308`), 78 characters with its brackets and commas and 80 with the comma before the next: 80,000,000 characters; the faces of such a mesh need under a tenth of that. 100,000,000 is the round figure above it. No run ends in a crash rather than a `line L:` error: the reader counts a call's arguments toward the 64, a left-deep operator chain and an `else if` chain are read and run in a loop, and a run that nears the end of its stack is refused at the line.

**Built-ins** (T-246 added `str`, by the filter's answer, not yet the person's): `len(x)` (a list or a string), `sin cos sqrt floor round abs` (one number), `min max` (two numbers), `push(list, v)`, `pi()`, and `str(x)`, one argument: a number as its shortest round-trip text (`str(3)` is `"3"`, as a computed number reaches a tool), a bool as `true`/`false`, a string as it is; a list, object or null is refused. So a name is built as `"step" + str(i)`.

**Defaults open to loosening** (T-243, refused in the strictest form because nothing settles them): a `param` precedes every other statement; a fn sees only its arguments, fns and built-ins (no `param`); a fn's `return` is its last statement and its only one; a fn is declared before it is called (it may call itself); a named result is a new `let`, never an assignment; `pi` is called, `pi()`; `min` and `max` take two arguments; string + number is refused, use `str` (T-246, the filter's answer); `{` ends its line and `}` stands on its own; a field name and a `.`/`[` stand against what they follow.

**Alternatives:** an embedded JavaScript engine (Jint 4.18.1, probed at planning: a deterministic statement cap, errors with lines, `Math.random` and `Date` present), weighed and not taken; our own language compiled to a stack machine whose words are the tools, not built; a flat list of calls with named results (loops unrolled). Raw postfix as the syntax an agent writes was never under consideration.
**Would change if:** an agent's scripts keep tripping over a default above, or a statement form is needed that this grammar cannot write.
**Enforced by:** `ScriptLanguageTests`, `ScriptReaderTests` and `ScriptPartTests` in `tests/Carve.Core.Tests/Scripts/`.

### The statement format

**Certainty:** Settled · **Strictness:** Rule

M-35 made this format the subset of [the language](#the-language) whose statements are all tool calls with JSON values; it is what `save_script` writes, and every file M-34 read still reads, to the same statements (T-243). Since then `#` begins a comment, and a value is an expression of which a JSON value is one form; what follows is M-34's text.

A `.carvescript` is statements separated by newlines, each one tool call: `tool(name: <json>, name: <json>, ...)`, or `tool()` with no arguments. The tool name is `[a-z_][a-z0-9_]*`, as is each argument name; each value is one JSON value (RFC 8259), written as the MCP call took it, its numbers kept as their raw text. Whitespace, newlines included, may stand between any two tokens, so a statement may span lines, but two statements never share one; the one exception is that a newline may not stand between the tool name and its `(`, which the reader refuses. Nothing else is in the grammar: no comments, variables, keywords, loops or expressions, and no trailing comma. The person ruled the format on 2026-11-26 (M-34's planning); refusing a trailing comma and refusing a newline before the `(` are the implementer's defaults under T-230's Notes (refuse what the spec does not settle), not rulings, and open to loosening; `Carve.Core.Scripts` reads and writes it (T-230), the writer keeping a statement of 120 characters or less on one line and a longer one an argument a line.

**Alternatives:** the JSON of a `tools/call` per line (no new syntax, but a name for every value twice over and hard to edit by hand); positional arguments.
**Would change if:** the language needs a statement form `save_script` must write that this one cannot.
**Enforced by:** `ScriptReaderTests` and `ScriptWriterTests` in `tests/Carve.Core.Tests/Scripts/`, and `ScriptLanguageTests`' gatehouse digest.

### Addressing in a script

**Strictness:** Guideline

A script names elements through what earlier calls returned, through named groups and through `select` expressions. Literal ids are allowed: they replay exactly, because ids are deterministic, but they break when an earlier step's topology changes.

An exported script holds literal ids at first. Recording the `select` an id list came from, in place of the ids, is a later refinement.

**Alternatives:** refuse literal ids in a script.
**Would change if:** exported scripts prove too brittle to edit.

### Parts are values, and functions that return them are pure

A script function returns a part: geometry with its materials, UVs and grain. The caller places it. Ids are local to the part being built, so a change inside one function cannot shift ids anywhere else.

Such a function does no I/O, runs under a step and face budget, and gives the same part for the same arguments. It is registered with the host, not a plain function of the language, so Carve sees each call: a second call with equal arguments is an `instance_of` the first ([M-9](../milestones/M-9-parts.md)), and a rerun rebuilds only the parts whose function or arguments changed.

Functions build at the origin; position is placement, never an argument, or two beams at different x would not share a mesh.

**Alternatives:** functions as plain script code that calls tools on the session's model, with no part value and no sharing.
**Would change if:** real scripts mostly need functions that edit an existing part in place.

### A generated part records where it came from

**Certainty:** Settled · **Strictness:** Rule

Every `run_script` records, in the model's `generated` (file version 11, written only when there is a generated mesh), the script's full path, its SHA-256, the merged params, and the meshes the run made, each with its content hash. A nested run records its own meshes under its own path; the outer run records only what its direct statements made. A script whose statements include `clear()` or a whole-model `open(...)` replaces everything, and records every mesh it made after that point.

**Ownership.** A statement that changes or deletes a mesh the run did not make is refused, naming the line and the owner: `line 12: define_mesh: 'post_3' was made by hand, not by this script`, or `... was made by fence.carvescript`. The check compares each mesh before and after each statement, never per tool, so a new tool is covered. Meshes recorded for the same script path by an earlier run count as the run's own; meshes are told apart by name.

**A rerun** of a path the record holds may redefine its earlier meshes. At its end the earlier meshes it did not make again are removed, with their own parts, and its record entry is replaced in place; `run_script`'s result gives `replaced` and `removed`. A rerun that would remove a mesh another part is an instance or child of is refused, naming the part, and keeps nothing (the person's, Waystone review, 2026-11-29). A failed run keeps the old record. Reruns happen only on `run_script`: a whole-model `open` names in `out_of_date` each run whose script is missing or whose bytes no longer match, with its meshes, and reruns nothing.

**The caller owns what it ran** (Waystone's filter's answer, 2026-11-29, not yet the person's): an outer script may change or delete a mesh a script it ran (a nested `run_script`, at any depth) made earlier in the same run. The mesh stays recorded under the inner script, at the hash the inner script left it, so the change reads as a hand edit. The reason: the strict reading breaks *An exported script replays to the same model*, since a hand edit after a run is a statement of the replay script. A delete is a hand edit as much as a change (RV-114 W2: a session's `delete_mesh` of a generated mesh replays as a statement).

**A rerun equals a run from `clear`** (M-36, T-291): whatever a rerun kept, the model is byte for byte what the same script makes from `clear`, its meshes, parts and materials in that order (`Model.Reordered`, RV-157 P6). Keeping is only speed.

**Exceptions:** what the script does not own stays, as a rerun has always left it. (1) A hand-made mesh, material or part keeps its place. (2) In a script that does not start with `clear()`, a material the script once defined and no longer does stays, as M-35 leaves every material. The person's ruling, 2026-12-11 (RV-158 R2): both accepted; `help scripts`, `guide/scripts.md` and this record say it in one wording.

**Alternatives:** the script is only a way to make a file, with no link kept; ownership by tool, which a new tool would slip past.
**Would change if:** M-36's part functions need a finer owner than a mesh name.
**Enforced by:** `RerunToolTests`, `RunScriptToolTests`, scenario-replay's every-tool session.

### A hand edit to a generated part

**Certainty:** Settled · **Strictness:** Rule

The person's ruling (M-35's planning, 2026-11-28): "overwrite and warn, naming each mesh whose edits were lost. A new tool `detach` cuts a mesh loose from its script first."

As built (T-247): a recorded mesh whose content hash no longer matches is still replaced by the rerun, and the result's `warnings` names each mesh whose hand edits were lost, folded past three as other warnings are. `undo` takes the whole rerun back. `detach {meshes}` cuts each mesh loose from its run's record, so it is hand-made from then on; it is one undo step, journalled, and may be a statement. A name that is not generated is refused, and after a detach a rerun that would make that mesh is refused under the ownership rule.

As built (M-36, RV-157 P2; Waystone's filter's ruling, for the person to confirm): detaching a placed owner drops its placement too and leaves its instances to the script; a rerun that no longer places the owner makes the next placement of its call the owner.

**Alternatives:** refuse the rerun until the mesh is detached or the edit undone; replay the hand edits after the regenerated mesh, from the journal.
**Enforced by:** `RerunToolTests`.

### Mirrored placement

**Certainty:** Settled · **Strictness:** Rule

A part placed with a negative scale would have its winding reversed. M-36's planning settled it, with M-10's mirror in hand: a mirror in placement is refused, naming the fix. `place` with a `scale` component below 0 is refused at its line ("a mirrored part is a second part function, or mirror inside the body"), and the part tools take each component > 0, since Empyrean's split load refuses a mirrored node. A mirrored hinge or shutter is a second function call, or a `mirror` edit (M-10) in the body.

**Rejected:** *a mirrored call becomes its own mesh*, with winding corrected, sharing nothing: it hides that the copy shares nothing, where the refusal names a fix that gives the same mesh in the open.
**Enforced by:** `RunScriptPartTests.A_bad_placement_is_refused_naming_its_line` (place), `PartTreeTests.WithPart_refuses_each_bad_field_by_name` and `PartToolsTests` (the part tools), and M-36's acceptance plant (mirrored shutters).

### Shared UVs against anchored UVs

**Certainty:** Settled · **Strictness:** Rule

Instances share one mesh and so one set of UVs: part-local, in metres, never mirrored. A wall whose stone courses must line up with its neighbours ([M-37](../milestones/M-37-real-sizes.md)'s anchor) needs UVs that depend on where it is placed. M-36's planning settled it for M-36: each placement may carry a `uv_offset` [u, v] that shifts its UVs while the base mesh stays shared, allowed on an owner and an instance and refused on an empty part, which has no UVs. M-37's anchor computes the offsets.

At export, instances with equal offsets share one glTF mesh and an instance whose offset differs gets its own, shifted, as an interim: engine need 9 (D-1), the loader honours no `KHR_texture_transform` and no per-node UV offset.

**Rejected:** *per part* (a part with a world-anchored projection is never an instance): it gives up the shared mesh where a wall repeats most.
**Enforced by:** `PartsKeepUvOffsetTests` (the model and the file), `PartKeepUvOffsetToolTests`, `PartUvOffsetRenderTests`, `GlbPartsTests.Instances_with_equal_offsets_share_a_mesh_and_one_with_another_offset_has_its_own_shifted_one`, `RoomLoadTests.The_beams_share_one_mesh_and_the_tiles_with_distinct_offsets_each_have_their_own`.

### A script builds whole meshes and edits them, never single elements

A script has `define_mesh`, the generators and the edit tools. It has no "add one face to this mesh" primitive. Every edit goes through T-71's provenance, so colours, groups, weights, UVs and hard edges are carried without the script's author doing anything. T-71's paper run of an agent-written bevel showed what happens otherwise: stretched UVs and a hard flag on the wrong edge, unnoticed by the author.

Winding and unmirrored UVs are promised for generators and for a projection made after the geometry is final. `define_mesh` in a script promises neither, and a moved vertex still keeps its corner UVs (T-71, decision 3).

**Alternatives:** element-level construction in scripts from the start.
**Would change if:** atomic edits (below) make element-level work safe.

### Every edit is a sequence of atomic operations

**Certainty:** Leaning (M-39, 2026-12-18) · **Strictness:** Invariant

The kernel names a small set of atomic edits (a vertex from a blend of sources or an offset; a face from a source face; an edge split into a chain; removal; a face's loop rewritten), from which `Commit` builds one valid mesh, carrying every attribute layer from what the atoms recorded. Every edit tool is written as a sequence of them. T-71's `EditProvenance` is most of this set already.

What is held without exception (narrowed by RV-164): a mesh edit builds its mesh only through `MeshEditor.Commit`, and the mesh is validated at the edit's last `Commit`. The claim does not cover:

- validation atom by atom: the atoms do not validate one by one, and subdivide's inner levels commit with the internal `validate: false`, so only its last level is checked;
- layers set after `Commit`, outside the carry: decimate (`Decimation.cs`) and displace's flip step (`HeightFlips.cs`) patch UVs with `WithUvs`, plane cut (`PlaneCut.cs`) marks its caps' edges with `WithShade`, and `MeshEdits.cs` remaps or trims morph targets with `WithTargets` (twice). These build no mesh, and the guard below does not see them.

This is a C# API first. It is proved on one operation written on the atoms alone, in [M-39](../milestones/M-39-atomic-edits.md).

What it is expected to shorten is an operation that is mostly topology. The edits run 150 to 570 lines today, and most of that is geometric decision and refusal text, which an atomic layer does not touch.

**As built (M-39, written up by T-258 on Claude Opus 5.5).** The atom set is `MeshEditor` in `src/Carve.Core/MeshEditor.cs` (T-251, widened by T-253, T-254 and T-255):

- `new MeshEditor(PolygonMesh source, LayerRegistry? layers = null)`: one edit, the layers carried at `Commit`.
- `int Blend(Stencil sources, Vector3 position)`: a new vertex, a weighted blend of sources.
- `int Offset(int source, Vector3 position)`: a new vertex copied from one source (an extrude's ring).
- `void Place(int vertex, Vector3 position, Stencil? remade = null)`: a source vertex moved, or re-made from a stencil (subdivide's vertex points; the `remade` stencil is Waystone's filter's ruling on T-251, not yet the person's).
- `int AddFace(Face face, FaceOrigin origin)` and `AddFace(Face face)`: a new face, from a source face or with default values.
- `void Rewrite(int face, Face loop, FaceOrigin origin)` and `Rewrite(int face, Face loop)`: a live face's loops replaced, its id kept.
- `IReadOnlyList<int> Split(int a, int b, chain)`: an edge split into a chain, put into every face on it (and the internal `SplitVertices`, the chain without the faces, for subdivide).
- `void RemoveFace(int face)`, `void RemoveVertex(int vertex)`: tombstones.
- `void EdgeFrom(int a, int b, IReadOnlyList<(int A, int B)> sources)`: a new edge's hard mark and seam from old edges (T-255's; mirror's edge copy uses it too).
- `EditResult Commit(extruded, split, remap)`: one `PolygonMesh.Edit`, the layers carried from what the atoms recorded (an internal `validate: false` form joins subdivide's inner levels unchecked).

Every edit moved onto them: move, rotate, scale, extrude, displace, subdivide (T-253), and the cuts through `FaceSplit`, plane cut's caps, tessellate, merge, bridge, delete, mirror, and two the planning did not name, decimate and displace's flip step (T-254). The one new operation, a one-segment bevel (`MeshBevel`, T-255; the `bevel` tool, T-256), is written on them alone.

**Lines per edit, before and after, counted one way** (T-258, a script over `git show f10a6820`, M-39's start, against the tree after T-257). Lines are a method's non-blank, non-comment lines. *Atom* lines name the kernel's edit machinery: before, a call to `PolygonMesh.Edit`, `Create` or `Assemble`, `EditProvenance` or a `provenance.` record, or `EditResult.From`; after, `new MeshEditor` or a call to one of its atoms or `Commit`. *Refusal* lines are a `MeshError` or `Refused(` expression, every line of it. The rest is *decision*: geometry, planning, tolerances, the conditions refusals guard, and plumbing. The counts differ by a line or two from T-253's and T-254's own tables, which drew the atom line a little differently and did not split out refusals; T-255 counted its guards with its refusals (20, here 13).

| edit | lines before → after | atom | refusal | decision |
|---|---|---|---|---|
| `Move` / `Rotate` / `Scale` (wrappers) | 9 / 19 / 22 → same | 0 → 0 | 12 → 12 | 38 → 38 |
| `Reposition` (what they share) | 69 → 71 | 2 → 3 | 8 → 8 | 59 → 60 |
| `Extrude` | 79 → 66 | 6 → 5 | 11 → 11 | 62 → 50 |
| `Displace` | 74 → 75 | 2 → 3 | 20 → 20 | 52 → 52 |
| `Subdivide` | 24 → 32 | 1 → 3 | 4 → 3 | 19 → 26 |
| `Subdivision.Once` | 125 → 105 | 6 → 7 | 0 → 0 | 119 → 98 |
| `FaceSplit.Split` (plane cut, loop cut, knife) | 129 → 131 | 7 → 6 | 8 → 7 | 114 → 118 |
| `PlaneCut.Cut` (with caps) | 68 → 71 | 2 → 6 | 8 → 8 | 58 → 57 |
| `Tessellation.Tessellate` | 137 → 134 | 7 → 6 | 11 → 10 | 119 → 118 |
| `FaceMerge.Merge` | 124 → 126 | 3 → 5 | 13 → 13 | 108 → 108 |
| `Bridge.Join` | 42 → 43 | 4 → 3 | 10 → 10 | 28 → 30 |
| `MeshDelete.Delete` | 14 → 16 | 2 → 4 | 3 → 3 | 9 → 9 |
| `MeshMirror.Mirror` | 63 → 56 | 6 → 5 | 8 → 8 | 49 → 43 |
| `Decimation.Decimate` | 209 → 210 | 2 → 5 | 9 → 8 | 198 → 197 |
| `HeightFlips.Flip` | 79 → 77 | 4 → 3 | 1 → 0 | 74 → 74 |
| **The 17 existing edits** | **1,286 → 1,263** | **54 → 64** | **126 → 121** | **1,106 → 1,078** |
| `MeshBevel` (new, the whole file) | — → 167 | 9 | 13 | 145 |

So atoms are about 5 percent of an edit's lines, before and after: 64 of 1,263 in the existing edits, 9 of 167 in the bevel. Refusal text is about 10 percent and geometric decision about 85. Moving the edits saved 23 lines in all (2 percent), most of it in extrude, subdivide and mirror, where provenance and id arithmetic moved into the atoms. The atoms did not shorten the edits; they made the layer carry and the id bookkeeping one contract instead of seventeen.

**Subdivide's time on the atoms** (T-253, `samples/arms-cage.carve` at 2 levels, Release, median of medians over three processes): 226 ms against 172 ms before, about 1.3x (1.3 to 1.5 with the run-to-run spread). The first version was about 1.75x, past the spec's 1.5x line; the person chose one optimisation pass and then to accept what it reached (2026-12-18). The other edits' times were not measured.

**What the atoms caught while the bevel was written** (T-255): nothing at run time. No atom refusal and no `Commit` refusal fired; the two mistakes made were caught by the bevel's tests. The atoms shaped it instead: a stencil may not name a removed vertex, which fixed the call order (blend, then remove); and reading the carry showed that `Split` gives both pieces of a split edge its hard or seam mark, which at a bevel would leave a mark on a pair naming a removed vertex, so the bevel makes its split points as `Blend`s and each remnant side's mark with `EdgeFrom`. The bevel also needed what the set lacked: `EdgeFrom`, an edge layer's create rule, `FaceOrigin.ValuesFrom` and three agree-across rules (about 90 lines of kernel beside the bevel's 167).

**Was the bevel shorter and safer on them.** Shorter: there is no bevel without the atoms to compare, so not measured; the atoms are 9 of its 167 lines, and what they spared it (provenance records, id arithmetic, the layer carry) is the 2 percent the existing edits lost. Safer: by construction more than by catching. Every layer was carried right without the bevel naming any (the failure T-71's paper run of a hand-written bevel showed), and its tests found no layer wrong; but no atom check caught a bevel mistake. The trigger below is met in part: not clearly shorter, safer only in what it never had to write.

**Enforced by:** `EditGoldenTests` (185 cases of every edit on a corpus of fixtures, Carve file bytes and `EditResult` text: T-252's 179, committed before any edit moved and unchanged since, and 6 added by RV-164's fixes from the moved code, for decimate and displace's refine) and `AtomsOnlyGuardTests` (T-254: fails on a `.Edit(`, a new `EditProvenance` or `EditResult.From(` in any Core file but `MeshEditor.cs`, `PolygonMesh.cs` and `EditProvenance.cs`, and on `PolygonMesh.Create(` outside the file reader and the generators; widened by RV-164 in `61f91018` to `PolygonMesh.Assemble(` and `.WithVertices(` outside `Model.cs` and `Skinning.cs`, which join whole meshes unchecked, and `EditResult.Made(` outside the five files that re-wrap a finished result, `Align.cs`, `Displace.cs`, `HeightFlips.cs`, `MeshEdits.cs` and `PlaneCut.cs`). `MeshEditorTests` (T-251) holds each atom to a valid mesh and the same bytes as the edit by hand; `BevelTests` holds the bevel to the atoms alone.

**Alternatives:** leave the edits as they are, each calling `EditProvenance` its own way.
**Would change if:** M-39's operation is no shorter or safer on the atoms than without them (met in part, above); or M-14's operations written on the atoms (any-vertex corners, rounds, solidify) each need kernel additions as the bevel did, so the set does not settle.

### Operations written by a consumer

**Certainty:** Open · **Strictness:** Rule

A language over the atoms would let a consumer write an operation Carve lacks, inside Carve, where each step is checked, while the native one waits in the backlog. An operation several consumers have written for themselves is then a backlog item with a reference implementation.

**Options:**

- *Build it*, on the stack machine of *The language* if that option is taken, so scripts and operations share one machine.
- *Do not build it*; new operations are C# on the atomic API, and a consumer's workaround is a script of existing tools.

**Working assumption:** not built. No milestone is reserved.
**Decided by:** M-39's result, and whether M-35's language is ours.

**M-39's result, and a recommendation (T-258, on Claude Opus 5.5; not a ruling: this stays Open for the person).** Both inputs are in. M-35's language is ours, a tree-walking interpreter rather than the stack machine, so the first option's shared machine would be that interpreter. M-39's numbers (above): atoms are about 5 percent of every edit's lines (64 of 1,263; 9 of the bevel's 167), refusal text about 10, geometric decision about 85.

The recommendation is **do not build it now**. A language over the atoms would hand a consumer the 5 percent that was already small and leave them the 85 percent: the offsets, the tolerances, the planning of which pieces to make. That needs vectors, loops and conditions over elements, which is M-35's language with element access, not a language over atoms. And the atom set did not hold the first new operation: the bevel needed a new atom (`EdgeFrom`) and new layer rules in the kernel, so a consumer could not have written it from outside without a Core change. A consumer's working route stays a script of existing tools, and an operation several consumers want is a backlog item, written in C# on the atoms, where the edit goldens and the atoms-only guard hold it.

What would argue for building it: M-14's any-vertex corners, rounds and solidify landing on the atoms with no kernel addition (the set is closed), and consumers asking for operations that are mostly topology (a poke, an inset), where the decision share is small. A middle option, not one of the two above, is element-level statements in scripts, which *A script builds whole meshes* above keeps out until atomic edits make element-level work safe; M-39 shows the layers are carried safely, but not that an agent writes the geometry well.

### GPU acceleration waits for a measurement

**Strictness:** Guideline

Nothing here is designed for a GPU until a profile shows a need ([T-184](../tasks/T-184-profile-mesh-edits-bakes-and-renders-before-any-gpu-work.md)). The only recorded speed problem is patina's evaluation at 8192 (T-130).

If the need appears, the idea to test is the person's: operations built only from parts that each have a GPU translation are GPU-capable by construction. That holds for whole-array arithmetic with no decision between steps (stencils applied to every vertex, a bake over every texel, a texture graph), and gives compatibility, not speed: a chain of capable steps still needs fusing. Element-at-a-time topology edits stay on the CPU. So the atomic set would have two tiers, and the guarantee applies to the bulk tier.

M-39 named only the element-at-a-time tier; the whole-array tier was not named (ruled at M-39's planning, 2026-11-28) and still waits on T-184.

**Alternatives:** design the atoms as bulk operations from the start.
**Would change if:** T-184 shows mesh edits or bakes are slow enough to matter on a consumer's models.

## Alternatives rejected

- **Exporting the undo history itself.** It holds snapshots and tool names, no arguments, and 100 steps.
- **Boolean subtraction** (the request's item 10). D-1's decision at M-5 stands: a cut is a set of mesh edits. M-36's wall with openings covers the case the request raised, and the request ranks it Low.

## Open questions

- Skeletons, weights, clips and morph targets in a script. The statements are the tools, so they come with the format, but nothing here is designed around them. fps-arms is the evidence that they are wanted.
- One script calling another, and where shared functions live.
- Whether patina's graphs and a script's parameters should be exposed the same way (T-139).
- Whether the journal should be readable in a session, as a tool, before any export.
