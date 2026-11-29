---
description: >-
  A script with variables, loops and call-time parameters builds a model, and a rerun replaces only what it generated
---
# M-35 — A model from a script

**Status:** Active

**Depends on:** M-34

**One-liner:** *A script with variables, loops and call-time parameters builds a model, and a rerun replaces only what it generated*

## What this milestone delivers

An agent writes a model as a short program and changes it by changing the program: a variable, a loop, a parameter given at the call.

- Variables, arithmetic, loops and small functions over [M-34](M-34-say-it-again.md)'s statements, so "four beams at these x positions" is one line.
- Parameters with defaults, set in the `run` call (`window_width=1.4`), so a rerun needs no file edit.
- A step and face budget, and a refusal that says which was passed and at which line.
- The Carve file records which meshes a script made, with the script's path and parameters. A rerun replaces those and leaves the rest of the model alone.
- A quiet result: counts and bounds for each mesh, warnings folded.

Content: a sample that is plainly parametric (a staircase by step count and rise, or the barrel by stave count), its script committed, rendered at three settings of one parameter.

Plans against [D-8](../design/D-8-scripts-the-call-journal-and-atomic-edits.md).

## Estimated size

About **6 tasks**:

1. The language: the choice made, then its parser or its embedding, with line-accurate errors.
2. Parameters and the budget.
3. Generated meshes recorded in the Carve file (a new file version), and rerun.
4. Hand edits to a generated mesh: the rule D-8 leaves open, built.
5. The parametric sample and its scenario.
6. Acceptance: fresh agents write a script from a brief, then meet a changed brief with a parameter.

## Why

The stone-room project's feature request (2026-11-22, item 1, rated High): its room was built from a 300-line Python script because loops and variables were what the job needed, and the edit tools have neither.

## Open at planning

- **The language** (D-8, Open, the person's call): an embedded existing language, or our own compiled to a stack machine. Write M-34's exported scripts in each candidate first.
- A hand edit to a generated mesh: overwrite with a warning and a detach flag, refuse, or replay (D-8, Open).
- Does a rerun happen only on `run`, or does `open` offer it when the script is newer than the file?
- This milestone adds a Carve file version. So do M-29, M-37 and M-38: none of them runs beside another.

**Decided at planning (2026-11-28).** Every ruling below is the person's.

- **The language**: our own, a superset of M-34's statement format, run by a tree-walking interpreter in `Carve.Core.Scripts`, with no dependency. Every existing `.carvescript` stays valid, and `save_script`'s format is unchanged. An embedded JavaScript engine (Jint 4.18.1, probed at planning: a deterministic statement cap, errors with lines, `Math.random` and `Date` present) was weighed and not taken. The stack machine is not built.
- **Syntax**:
  - `#` comments, `param name = literal`, and `let` (block-scoped; a `let` may be reassigned, a `param` may not);
  - `for i in a..b { }` (b exclusive), `if` / `else`, and `fn name(args) { ... return expr }` (a fn may not call a tool);
  - numbers are doubles, with `+ - * / %`, comparisons and `and`/`or`/`not`; `+` joins strings and lists;
  - lists are immutable: `push(list, v)` returns a new list;
  - built-ins `len sin cos sqrt floor round min max abs pi`;
  - a literal keeps its raw text, and a computed number reaches a tool as shortest round-trip text.
- **Named results**: `let r = extrude(...)`. `r` is the tool's result at verbosity `full`, whatever verbosity the call passed.
- **Params**: `run_script(path, params: {...})`. An unknown name or a value that is not a number, string or bool is refused before anything runs.
- **The journal** records the `run_script` call with its params, so `save_script` writes `run_script(...)` lines. That makes `run_script` a statement:
  - depth is capped at 8, and a cycle is refused naming the chain;
  - the budget is shared across the whole run;
  - a path resolves against the calling script;
  - `save_script` warns when the called file's bytes have changed since the run.
- **Budget**: fixed at 1,000,000 steps and 250,000 faces (the faces of the meshes the run created), with no argument to change it. Passing either is refused, naming which budget and the line, and keeps nothing.
- **Ownership**: a run records the meshes it created, by name, with the script's path, SHA-256 and params, and each mesh's content hash.
  - A statement that changes a mesh the run did not create is refused, naming the line and the owner.
  - A rerun of the same path replaces its own meshes and leaves the rest alone.
  - A script with `clear()` or a whole-model `open(...)` is a whole-model script and replaces everything.
  - Meshes are told apart by name (`define_mesh` with an existing name replaces it).
- **A hand edit to a generated mesh**: overwrite and warn, naming each mesh whose edits were lost. A new tool `detach` cuts a mesh loose from its script first.
- **Rerun only on `run_script`.** `open` names generated meshes whose script is missing or changed, and reruns nothing.
- **File version 11** = version 10 plus a top-level `generated`, written only when there is a generated mesh. M-32's T-145, still titled "version 10", renumbers when M-32 is next planned. M-32, M-37 and M-38 do not run beside this milestone.
- **The sample**: the staircase, `samples/stairs.carvescript` (`steps` 8, `rise` 0.18, `going` 0.28, `width` 1.0, one block per step named `step<i>`), shown at steps 4, 8 and 12 from the right side and from a three-quarter view, beside a hand-made `landing` that no rerun touches.
- **Acceptance**: a fence (posts by count and spacing, two rails), then a changed brief (7 posts at 2.4 m) met by params alone. The planted fault is in the files: `start.carve` holds a hand-made `post_3` beside the client's `gate`. Round 1 runs on Opus 5.5 and round 2 on Sonnet 5.5, with `--tools "Read,Write,Edit"` held to the round folder.
- No sound or motion, so there is no listening or real-time pass for the person. The frames are reviewed by subagents. After the merge, refreshing the published `carve` copy is the person's step.

The agreed sketch (the side view, from the right; the landing's place is schematic):

```
steps: 4          steps: 8            steps: 12
                                                ┌┐
                                               ┌┘│
                                              ┌┘ │
                          ┌┐                 ┌┘  │
                         ┌┘│                ┌┘   │
                        ┌┘ │               ┌┘    │
     ┌┐                ┌┘  │   ┌───┐      ┌┘     │
    ┌┘│               ┌┘   │   │lnd│     ┌┘      │
   ┌┘ │              ┌┘    │   └───┘    ┌┘       │
  ┌┘  │             ┌┘     │           ┌┘        │
  └───┘             └──────┘           └─────────┘
```

**Order**:

| Wave | Tasks | Notes |
|---|---|---|
| 1 | T-243, T-244 | Run side by side. T-243 works in `Scripts/`; T-244 in `Model.cs` and `CarveFile.cs`. |
| 2 | T-245 | Needs T-243. |
| 3 | T-246 | Needs T-245. |
| 4 | T-247 | Needs T-244 and T-246. |
| 5 | T-248, T-249 | Run side by side. Both add to `Carve.slnx` (and T-248 to `tests.json`): keep both sides. |
| 5b | T-261 | Added 2026-11-29 by the person's ruling: a tool that removes a whole mesh, before the acceptance run. Needs T-247. |
| 6 | T-250 | Needs T-248, T-249 and T-261. |

## Required tasks

- [ ] [T-243](../tasks/T-243-the-script-language-s-parser.md) — Carve.Core.Scripts reads M-35's language, a superset of M-34's statement format, into a tree, with line- and column-accurate errors
- [ ] [T-244](../tasks/T-244-carve-file-version-11-the-record-of-generated-meshes.md) — The Carve file records which meshes a script made, with the script's path, hash and parameters, as version 11, written only when there is such a mesh
- [ ] [T-245](../tasks/T-245-the-script-language-s-interpreter-and-step-budget.md) — Scripts run with variables, loops, functions, named results and parameters under a fixed step budget, deterministically, in Carve.Core
- [ ] [T-246](../tasks/T-246-run-script-takes-parameters-and-runs-the-language.md) — run_script runs M-35's language with params given in the call, a face budget, named results and nested run_script statements, and the staircase sample
- [ ] [T-247](../tasks/T-247-a-rerun-replaces-only-what-the-script-made.md) — A rerun of a script replaces the meshes it made and leaves the rest alone, warns on lost hand edits, detach frees a mesh, and open names stale ones
- [ ] [T-248](../tasks/T-248-the-staircase-scenario.md) — A scenario runs the staircase sample at 4, 8 and 12 steps beside a hand-made landing, seen from two views with every pixel worked from boxes
- [ ] [T-249](../tasks/T-249-fence-acceptance-checks-and-round.md) — The checks, round folder and negatives for M-35's fence acceptance run, shown catching every planted break on a reference round
- [ ] [T-261](../tasks/T-261-a-tool-removes-a-whole-mesh.md) — A new tool delete_mesh removes one whole mesh by name, so an agent can drop a hand-made old attempt before a script makes that name
- [ ] [T-250](../tasks/T-250-a-model-from-a-script-acceptance-run.md) — Fresh agents on Opus 5.5 and Sonnet 5.5 write a fence script from a brief, then meet a changed brief by parameters alone

## Retrospective
