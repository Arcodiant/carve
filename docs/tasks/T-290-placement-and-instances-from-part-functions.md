---
description: >-
  run_script builds each part function's call at the origin and places it, a repeat call with equal arguments as an instance, children named placement/child
---
# T-290 — Placement and instances from part functions

**Status:** In Progress

**Pri:** P1

**Milestone:** M-36

**Batch:** — (standalone)

**Depends on:** T-288, T-289

**Verify:** server-unit, scenario-replay

## Goal

A script that declares part functions and places them builds a part tree in `run_script`. Each call is built once at
the origin, each repeat call with equal arguments is an instance of the first, and a body's children are named
`placement/child`.

## Scope

- **The host** (`ScriptRun` in `RunScriptTool.cs`, or a file beside it) implements T-288's placement member.
  1. **Build the call.** A call key not yet built in this run runs its body against a scratch model at the origin,
     with the same served tools in-process as statements use now.
  2. **Refused inside a body**, naming the line: `open`, `clear`, `run_script`, `define_part`, `delete_mesh`,
     `detach`, `keep_level`, and the skeleton, weight, clip and target tools.
  3. **Join.** Every mesh the body made is joined (`Model.Join`), in the order made, into the part's one mesh.
     Materials the body defines go to the model's table; the same name with a different definition is refused.
     Interior and outward meshes in one body are refused, naming both.
  4. **Name and place.** The first placement of a key owns the joined mesh under its own name. A later placement of
     the same key is `instance_of` that owner. Children the body placed become parts named `placement/child` under the
     placement. A repeat call's children are instances of the first call's children, the empties copied. A body's
     child name containing `/` is refused.
  5. **Placement arguments**: `name` (required), `parent`, `translation`, `rotation`, `scale`, `uv_offset`, `keep`,
     `moves`, as `define_part` takes them. A scale with a component below 0 is refused, naming the fix: "a mirrored
     part is a second part function, or `mirror` inside the body".
  6. **Budgets.** The face budget counts a key's faces once.
  7. **The record.** Placements are recorded in the run's record (T-289's shape), and the ownership rules of M-35
     apply to placed parts as to meshes.
- **Texts.**
  - The `help scripts` topic (`ScriptsTopic.cs`) explains part functions, with a worked example (a beam placed three
    times and a window with a `glass` child), run as written by a test.
  - The `run_script` description gains one sentence, re-measured under 3,686.
  - Update [guide/scripts.md](../../guide/scripts.md) and [guide/parts.md](../../guide/parts.md).
- **Tests** (`server-unit`, in `ToolHarness`):
  - instances share their owner;
  - children named and instanced;
  - every refusal, with its line;
  - a run of equal calls builds each key once (counted);
  - `undo` takes the whole run back;
  - the result's counts.
- **Replay.** A stage line in scenario-replay: a session that ran a part script, exported by `save_script`, then
  cleared and replayed, saves the same file byte for byte.

## Notes

- **Ruled by the person (2026-12-02):**
  - the `part` block and a script-only `place`;
  - subtrees;
  - `placement/child` names;
  - mirror refused;
  - a UV offset per instance;
  - `keep`.
- What the body's result looks like in `run_script`'s answer (per part: counts and bounds, folded as M-23 folds) is
  this task's choice within D-8's rule "never the geometry". Write it down.
- B-19: `run_script` slows with the mesh count. Measure a run of 100 placements of 10 keys and record the time in
  `### As built`. If it is past 10 s, say so to the person; do not fix B-19 here.
- Design-heavy, building on T-288's API: an Opus member. Anything the spec does not settle (e.g. a placement's `parent`
  outside the run's own parts) goes back to the person.

### As built

Agents: two, both Claude Opus 5.5 (the first built, tested and wrote the texts and handed off at the tool-call checkpoint;
the second rebased onto T-292, verified and finished).

- **The host.** `src/Carve.Server/ScriptPlacements.cs`, beside `RunScriptTool.cs` (`ScriptRun` and `RunScriptTool` made
  `partial`). `Place` reads place's arguments as `define_part` does (name required, unknown argument refused, a scale
  component below 0 refused naming the fix). A call key not yet built runs its body once on a scratch model at the origin
  (`ModelStore.Swap`, a new internal, batch-only), joins the body's meshes with `Model.Join` in the order made, merges its
  new materials (a differing redefinition refused), and refuses interior with outward, naming both. Body refusals
  (`RefusedInBody`) are checked before anything runs: `ToolCalls` now descends into part bodies.
- **Naming and instances.** A top-level placement is committed with its children as `placement/child` (a child's
  `parent` becomes `placement/parent`). The first committed placement of a key owns the joined mesh; later ones are
  `instance_of` it; a key with no mesh is an empty. Children are kept per key, so a repeat call's children come out as
  instances of the first call's, empties copied, with no special case.
- **Budgets.** `CountedFaces` counts the run's created meshes, keys built and not yet placed, and the scratch models
  being built: a key's faces once.
- **The answer** (D-8, never the geometry): `parts {built, owners, instances, empties}` when a key was built; each owner's
  mesh is listed under `meshes` with its counts as any created mesh is. No per-instance bounds.
- **B-19 measure.** 100 placements of 10 keys: 10 builds, 355 ms in the unit harness, well under 10 s.
- **Choices the spec did not settle, strictest form.**
  - `parent` must name a placement made earlier by the same script outside any body, or earlier in the same body; a part
    outside the run is refused.
  - A `/` is refused in any placement name, not only a body's child.
  - Counts only in the answer (above).
  - The worked example places a joist three times and a window with a `glass` child, not a beam: the generators
    acceptance check (`ReferenceRound.No_description_or_help_text_names_a_piece_of_the_round`) forbids help text naming
    beam, lintel, handle, niche or doorway.
- **For T-291 (rerun by part).** Placements go into the run's record (T-289's `GeneratedRun`): `placements`, each with
  T-288's `call_key` and the part arguments as a JSON array text; owner meshes also go into `meshes` with their hash.
  Owners are per call key for the whole run (`owners`), across nested scripts. On finish a rerun removes instance and
  empty parts a frame placed before and not again, with their meshes; the dangling-part check ignores a part that is
  itself being removed. A rerun replaces a part of the same name by removing it and adding it again, so a rerun's part
  order can differ from a run from `clear`: T-291's byte-equal rerun has to handle that.
- **Tests.** `tests/Carve.Server.Tests/RunScriptPartTests.cs` (34 cases): the topic example as written, instances share
  their owner, children named and instanced, every body refusal with its line, equal calls built once (counted), face
  budget once, undo of the whole run, the result's counts, ownership and rerun removal. Replay:
  `scenarios/Carve.Scenario.Replay/PartsStage.cs`, last in `ReplayStages`.
- **Docs.** `help scripts` gains part functions with the worked example and a counts paragraph; `run_script`'s
  description gains one sentence (three others shortened, under 3,686). `guide/scripts.md` gains `## Part functions`;
  `guide/parts.md` one bullet, beside T-292's.
