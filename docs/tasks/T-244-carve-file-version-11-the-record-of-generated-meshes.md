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
