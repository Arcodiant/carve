---
description: >-
  A script with variables, loops and call-time parameters builds a model, and a rerun replaces only what it generated
---
# M-35 — A model from a script

**Status:** Done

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

Written 2026-11-29, before the person's go. The rebase onto `main`, the refactor pass and the review are still to come.

**As planned.**

- **The claim holds on what was run.** A script with params, `let`, `for`, `if` and `fn` builds a model, `run_script(path, params: {...})` changes it with no file edit, and a rerun replaces only what the script made:
  - T-250's fresh agents, round 1 on Opus 5.5 and round 2 on Sonnet 5.5, each wrote a fence script in one `Write` (params, loops, a helper `fn`) and met brief 2 (7 posts at 2.4 m) by params alone. Both rounds pass all 11 checks, round 1 after the person's ruling on the replay check (below). Each needed one `help` call.
  - scenario-stairs (T-248) runs `samples/stairs.carvescript` at 4, 8 and 12 steps beside a hand-made `landing` that no rerun touches, every pixel worked from the boxes. Its four breaks are caught, and a review subagent found no defect in its 8 frames and no choice for the person.
- **The members, in the planned waves**, plus T-261 (below):
  - **T-243**: the parser, one reader for M-34's format and the language, with line- and column-accurate errors; D-8 *The language* is Settled · Rule.
  - **T-244**: Carve file version 11, `generated` written only when there is a generated mesh; `CarveFile.MeshHash`.
  - **T-245**: the tree-walking interpreter, 1,000,000 steps, deterministic, numbers kept as raw text until arithmetic.
  - **T-246**: `run_script` runs the language with `params` and the 250,000-face budget; nested runs (depth 8, cycles refused); the journal records the `run_script` call; the stairs sample.
  - **T-247**: ownership, reruns, lost-hand-edit warnings, `detach`, `open`'s `out_of_date`, and the closing `detach` in exported scripts.
  - **T-248**: scenario-stairs and `samples/stairs.carve`.
  - **T-249**: the round folder, briefs, checks and negatives.
  - **T-250**: the acceptance run, and `FenceStep.cs` drawing the saved fences.
- **`cairn milestone M-35 verify`** (2026-11-29, at `16c72ec9`): every check passes but `review`, which comes after the person's go. 9 of 9 members are done and merged. 33 suites passed, 2 ran and 31 carried, every scenario, `server-regression` and `patina-regression` among them.
- **Models:**

  | Member | Model | Agents |
  |---|---|---|
  | T-243 | Opus 5.5 | 1 |
  | T-244 | Opus 5.5 | 1 |
  | T-245 | Opus 5.5 | 1 |
  | T-246 | Opus 5.5 | 2 (a hand-off at 60 calls) |
  | T-247 | Opus 5.5 | 4 (two hand-offs at 60 calls, one on a question) |
  | T-248 | Sonnet 5.5 | 2 (a hand-off on a question) |
  | T-249 | Sonnet 5.5 | 1 |
  | T-261 | Sonnet 5.5 | 1 |
  | T-250 | Opus 5.5 | 1 |

  No rework was traced to the Sonnet members.

**Not as planned.**

- **T-261 was added mid-milestone by the person's ruling.** The planted fault, a hand-made `post_3` in `start.carve`, could not be removed through carve's tools: `delete` keeps at least one face, and the ownership rule refuses a script that makes `post_3`. The person chose a new tool first. `delete_mesh {mesh}` landed before T-250, and both fresh agents used it before their first run.
- **Rulings by Waystone's filter, not the person, for the person to confirm or overturn:**
  1. T-243's strict defaults stand: a `fn` sees only its arguments, other fns and built-ins, not params; `param` comes before every other statement; `pi()`; `min` and `max` take two arguments; and `#` as a comment loosens two M-34 refusals.
  2. A `str` built-in, with string + number still refused. Without it the language could not build `step<i>`.
  3. An outer script may change a mesh a nested run made earlier in the same run; the change reads as a hand edit (T-247, "caller owns").
  4. An exported script ends with `detach(meshes: [...])` naming every mesh no run recorded, so a replay gives back the same file and record. `samples/gatehouse.carvescript` gained that line (15 statements). M-34's digest pin on it now covers the first 14 statements and asserts the 15th, and scenario-replay's expected journals gained the `detach`.
  5. scenario-stairs shows the face budget with three subdivided boxes in the run folder, not `steps: 50000`. That needs about 41,667 meshes and ran past 600 s; the growth is filed as B-19.
- **The person's rulings, through reviews:**
  - a rerun that would remove a mesh a part uses is refused (T-247);
  - a remove-mesh tool comes before T-250 (T-261);
  - T-250's replay check repeats any `delete_mesh` the agent made before its first `run_script`, still compared by content. T-249's check was written before `delete_mesh` existed.
- **T-247 was four checkpoints' worth of work.** Ownership, reruns, `detach`, `open`, the export rule and scenario-replay's 21 moved expectations were all one member.
- **Choices members made where nothing settled the rule**, each in its `### As built`:
  - T-245: whole-number `for` bounds and indexes, `==` on one simple type, short-circuit `and`/`or`, `round` half away from zero, one step per loop pass.
  - T-246: a nested error reads `line L1: run_script: inner.carvescript: line L2: ...`; `statements` counts each nested call; only the outer script's hash is journalled.
  - T-244: the record does not enforce one run per script path; `open mesh=` keeps the whole record.
  - T-261: a part with the removed mesh's name goes with it; a part using the mesh blocks `delete_mesh`, with no override.
- **Tests changed for the new rules:**
  - The ownership rule moved several M-34 cases onto meshes their own scripts made (`RunScriptToolTests`, `AtomicStage`, `VerbosityToolTests`).
  - `GeneratedFileTests`' sample test skips `stairs.carve`, which carries a record by design, and that file has a test of its own.
  - The tool count went from 48 to 50 (`detach`, `delete_mesh`).
- **`--resume` starts a fresh carve server**, so brief 2 began on an empty model in both rounds. Both agents first built a fence with no gate, noticed, reopened `fence.carve` and ran again. Both named it as what was unclear.

**Never verified.**

- Most rows of T-246's and T-247's break tables map a break to its test, but the breaks were not planted to see the tests fail. T-247's last two rows were.
- `sin`, `cos` and `sqrt` are not shown to give the same bits on other platforms.
- `save_script` does not notice a changed nested script. No test covers the order of the closing `detach` after a whole-model `open` brought in hand-made meshes.
- The frame-review subagent judged the landing's colours by eye. The fence's 0.1 m and 0.05 m cross-sections cannot be seen at 512 px; the 1 mm geometry check covers them.
- No fresh agent met `run_script`'s ownership refusal: `help scripts` names the round's own fault (below), and both agents used `delete_mesh` first.

**Known and left.**

- **B-19** (off-milestone): `run_script` slows sharply with the number of meshes it makes: 0.3 s at 250 stair steps, 6.9 s at 1,000, 50.2 s at 2,000.
- **The landing's +X face is left grey** in scenario-stairs. The Crate's `ColourRule.Lit` reads a coloured +X face 2 to 3 levels too dark at the three-quarter view, past its tolerance of 2. T-248 called it an engine need, but it is not in D-1's table, and it reads as Carve's own colour rule, not the engine.
- **Candidate follow-on tasks, not reserved:**
  - `help scripts`' example quotes this round's own names (`'post_3' was made by hand ... fence.carvescript`), so it gives away the planted fault; it needs a neutral example.
  - A server that starts empty gives no sign of it. A resumed session should keep the model, or `run_script` should say so.
  - A script run twice in one run keeps one record entry, with the last params.
- `verify` warns that no suite covers `CLAUDE.md`, `scripts/prepare-script-round.ps1` or `scripts/run-model-script-negatives.ps1`.
- `finish` left the folders `D:\Repos\carve\branches\task\T-243` to `T-250` and `T-261` behind, each its agent's working directory; git no longer tracks them.

**After the go (2026-11-29 to 30).**

- **The rebase onto `main`** (T-236, release 0.22.1) was clean, and **the refactor pass** removed duplicated record and hash code across `detach`, `delete_mesh`, `run_script`, `open` and `save_script`, with behaviour unchanged.
- **Review, three rounds before the rebase onto M-10, all on Opus 5.5:**
  - **RV-114**, four reviewers (Core language, file format and server, scenarios and acceptance, the whole diff), 24 findings, 8 Major, every one fixed with a test that failed first. Among them: stack overflows on long operator and `else if` chains, nesting past 64 not refused, memory unbounded, a script run twice in one run, `delete_mesh` and `open` breaking the replay, and the acceptance tests run by no suite (now `model-script-unit`).
  - **RV-116**, one reviewer checking those answers: 22 held. A replay broken by the server F2 fix was fixed, the refusal's owner corrected, the JSON cap raised, and a nested-`open` replay gap filed as **B-20**.
  - **RV-117**, one reviewer checking those: all held. Two narrow problems in the new detach bookkeeping were filed as **B-21**.
- **`finish` stopped on a moved `main`.** M-10 (release 0.23.0: `primitive`, `rotate`, `scale`, `mirror`) landed after RV-117. A subagent rebased M-35 onto it; the five conflicts were both sides' additions (the tool list, now 54 tools, `Carve.slnx`, `tests.json`, CLAUDE.md's samples row), and all 35 suites passed.
- **Review after the rebase, three more rounds, all on Opus 5.5:**
  - **RV-118**, the rebase and M-10's tools against M-35's rules: all held but one Major, `primitive` passing the face budget on a rerun. The first fix counted every mesh a statement changed, which went past the planning ruling ("the faces of the meshes the run created"), and was narrowed to meshes the run makes by name.
  - **RV-119**: the same gap by another path, `open(path, mesh: ...)`. Fixed at the root by the filter's answer: `ModelStore` reports every mesh it places by name (`Placed`), and the run counts those, so no tool list is kept.
  - **RV-120**: held, no findings; every server call into the store was checked against it.
- **The person's rulings in review:** strings and lists capped at 1,000,000 (a third fixed budget); only a successful `run_script` ends the acceptance replay window; the per-argument JSON cap raised to 100,000,000 characters (it was the fixer's own 1,000,000); B-20 filed, not fixed.
- **Waystone's filter's answers in review, for the person to confirm or overturn:** the closing `detach` leaves out meshes the script's own `open` brings back as hand-made, narrowed by the fixer to those no later step changed (with the filter's wording the hand-edited case replayed with a different record); "caller owns" extended from changes to deletes (W2); B-21 filed, not fixed, after a third round on the detach rules; the face budget counts a mesh `open(path, mesh: ...)` places, and round 6 was the last on that area.
- **Not checked:** the race fix in `save_script` (one read under the store's lock) has no test; memory for an argument near the 100,000,000-character cap was not measured through the real server; the run-conditions check (pinned model, carve the only server) has never run on a real round's transcript.

**For the next plan.**

- Check a planted fault against the tool surface at planning: M-35's needed a tool that did not exist.
- Measure a scenario's stress stage before writing its size into the plan (here, the face budget reached by many small meshes).
- Split a member that both adds a rule and changes what every earlier check expects, as T-247 did: the rule first, then its replay and export consequences.
- Keep help text and worked examples clear of an acceptance round's own names.
