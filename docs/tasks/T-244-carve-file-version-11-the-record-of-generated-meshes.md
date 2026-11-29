---
description: >-
  The Carve file records which meshes a script made, with the script's path, hash and parameters, as version 11, written only when there is such a mesh
---
# T-244 — Carve file version 11: the record of generated meshes

**Status:** In Progress

**Pri:** P1

**Milestone:** M-35

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit, server-unit

**Perf:** skip: Carve declares no heavy suites

## Goal

A `Model` carries a record of what scripts generated it. The Carve file writes that record as version 11, reads it back bit-exact, and writes a model without one byte for byte as before.

## Scope

- **The record** (in `Carve.Core`, beside `Model`): a list of runs. Each run has:
  - the script's path (absolute in memory);
  - the SHA-256 of the script's bytes, as hex;
  - the parameters as given in the call, merged over the script's defaults (names and number, string or bool values);
  - the meshes the run made, each with its name and a **content hash**.
  The record is a property of the model, so a `ModelSnapshot` (and so undo) carries it with no change to `ModelStore`.
- **The content hash of a mesh**: a public Core function, deterministic and engine-free. It covers everything the Carve file writes for that mesh (positions, faces, holes, tombstones, shading, UVs, colours, groups, materials, weights, targets, levels) and nothing else. Two meshes hash equal exactly when the file would write them equal. The simplest way is to hash the mesh's own serialised JSON; say what you chose. T-247 uses it to spot a hand edit.
- **Version 11** = version 10 with a top-level `generated` after `parts`. It is written only when the record is not empty. A model without one is written in the lowest version that holds it, as before, byte for byte. Older files read as before, with an empty record.
- **Paths in the file**: write each script path relative to the `.carve` file's folder when saving, and resolve it back on `open`, as the texture and graph paths do (find that route and reuse it). A path that cannot be made relative (another drive) is written absolute.
- **Reading refuses** a malformed `generated` with a message naming the field, as the other sections do. A run naming a mesh the file does not hold is kept, not refused: the mesh may have been deleted by hand.
- **Tests** (`unit`):
  - a round trip of a model with two runs;
  - version 10 and older files read as before;
  - every committed sample still writes byte for byte (search `tests/` and `scenarios/` for byte-comparing checks of `.carve` files and name them in `### As built`);
  - the hash changes on each kind of change and stays put on a no-op;
  - a path relative to a saved file in a subfolder, and one on another root;
  - malformed sections.
  Add a break table in `### As built`.
- **`CLAUDE.md`**: add `11 the record of generated meshes, version 10 with a top-level generated, T-244` to the Carve file line.

## Notes

- **Decides a format** (the file version, ruled by the person on 2026-11-28 as **11**; M-32's T-145 renumbers when M-32 is next planned). Write the record's types and the JSON shape in `### As built` for T-247. Opus.
- This task writes no record from a tool; T-247 does. Nothing in the product makes a version 11 file until T-247 lands, so no sample changes here.
- Runs beside T-243, which works in `src/Carve.Core/Scripts/`. Do not touch that folder or D-8's language sections.
- **Ask, don't land.** For example, if the hash cannot cover a layer without a second serialisation, ask.
- Hand off at about 60 tool calls. Rebase (never merge) onto `origin/milestone/M-35`. Run `finish` from inside the worktree and leave the folder.

### As built

Ran on Opus 5.5 (claude-opus-5-5), in one agent.

**For T-247: the types** (`src/Carve.Core/Generated.cs`).
- `GeneratedParam(string name, object value)`: a record; the value is a finite `double`, a `string` or a `bool`, else
  `ArgumentException`. A number keeps no raw text: it is written as the double's shortest round-trip text (`8`, `0.18`).
- `GeneratedMesh(string Name, string Hash)`: a record.
- `GeneratedRun(string script, string sha256, IReadOnlyList<GeneratedParam>, IReadOnlyList<GeneratedMesh>)`: `Script` (stored
  through `Path.GetFullPath`; refused when not fully qualified), `Sha256` (64 lowercase hex digits), `Params` in order,
  `Meshes` in order. Refuses a duplicate parameter or mesh name, a bad mesh name or hash. Equal by value, lists element by element.
- `Model.Generated` (`IReadOnlyList<GeneratedRun>`, empty by default) and `Model.WithGenerated(runs)`. Every `Model` change
  carries the record (it is a constructor field), so `ModelSnapshot` and undo carry it with no change to `ModelStore`.
  `Model.Create` (the file reader's route) and `PartPiece` (a new one-mesh model) start empty. Nothing checks that a run's
  meshes exist, nor that two runs name different scripts: those rules are T-247's.
- **The content hash**: `CarveFile.MeshHash(Model model, string name)`, the SHA-256, as lowercase hex, of the mesh's own
  text as a version 11 file writes it (`WriteMesh` at version 11: from its `{` and `"name"` line through its last key and its
  kept `levels`, before the closing brace). It is the file's own serialisation, not a second one, at a fixed version, so the
  hash does not move with the file's version. It covers positions, faces, holes, tombstones, colours, face materials (by
  name, not the material's definition), groups, weights (by bone name), shading, hard edges, UVs, seams, targets and levels;
  it includes the mesh's name. Not the part's transform or the skeleton itself.

**The JSON shape** (version 11 = version 10 with `generated` after `parts`, before `skeleton`; written only when
`Generated` is not empty; read only in a version 11 file, where it is required):

```
  "generated": [
    {
      "script": "scripts/stairs.carvescript",
      "sha256": "<64 lowercase hex>",
      "params": {"steps": 8, "rise": 0.18, "label": "oak", "open": true},
      "meshes": [
        {"name": "step0", "hash": "<64 lowercase hex>"}
      ]
    }
  ],
```

The script path is relative to the `.carve` file's folder with `/` (the texture and graph route, `RelativePath`), or
absolute as given when it has none (another drive); `open` resolves it with `Path.GetFullPath(Path.Combine(folder, ...))`,
as `ReadGraphSlot` does. `CarveFile.Write(Model)` without a folder throws for a model with a record, and `Read` with no
folder refuses one (`generated[i].script`), as for a graph. A run naming a mesh the file does not hold is kept.

**Tests.** `tests/Carve.Core.Tests/GeneratedFileTests.cs`: a two-run round trip (byte for byte, the exact block pinned,
a run naming a missing mesh kept), the record kept by model changes, the types' refusals, a script on another drive
(absolute, read back), the hash changing on each of thirteen kinds of change plus holes and a weight's bone and staying put
on five no-ops, the hash the same in a version 2 and a version 10 model, every `samples/*.carve` read with an empty record
and written back byte for byte (four hand-minified inputs, `arms-cage`, `cutter-src`, `scanner-src`, `toolkit-src`, were
never the writer's text: their written text round-trips instead), the version 10 fixture, `generated` an unknown key in
a version 10 file, seventeen malformed sections each naming the field, and no folder. The existing byte checks of older
versions still pass unchanged: `GraphSlotFileTests` (every sample, and v2..v9 pinned by SHA-256), `CarveFileV2Tests`,
`MaterialFileTests`, `MorphTargetFileTests`, `PartTreeFileTests`, `SampleMeshTests`, and the server's
`CarveFileVersion2Tests` and `ClipLibraryToolTests`; the scenarios that compare saved `.carve` files (Gatehouse, Morph,
Parts, Replay) save no record, so they are untouched and were not run.

**Pins moved, this task's own text only.** The version list "9 and 10" to "9, 10 and 11" in `CarveFileTests` and
`SaveOpenToolTests`, and their unknown-version probes from 11 to 12.

**Break table** (a change that would break each guarantee, and the test that catches it):

| Break | Caught by |
|---|---|
| `generated` written for an empty record, or a model without one in version 11 | `Every_committed_sample_...`, `GraphSlotFileTests` SHA pins |
| `generated` placed elsewhere, or a key or layout changed | `A_model_with_two_runs_...` (pinned block) |
| A number, string or bool not round-tripped | `A_model_with_two_runs_...` |
| A path written absolute when it could be relative, or not resolved on read | `A_model_with_two_runs_...` |
| A path on another drive refused or mangled | `A_script_on_another_root_...` |
| A run with a missing mesh refused | `A_model_with_two_runs_...` |
| A model change dropping the record | `The_record_is_kept_...` |
| The hash missing a layer, or moved by an unrelated change | `The_hash_changes_on_each_kind_...` |
| The hash taken at the file's version | `The_hash_is_the_same_whatever_version_...` |
| A malformed field accepted, or named wrongly | `A_malformed_generated_section_...` |
| `generated` accepted below version 11 | `A_generated_key_in_a_version_10_file_...` |

**README.** Nothing needed to change: no tool writes or reports a record until T-247. CLAUDE.md's Carve file line gains
version 11. save's and open's descriptions are not touched (T-247 makes the first version 11 file).
