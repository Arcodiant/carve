---
description: >-
  scenario-pack builds the terminal (housing, deck, two instanced cassette doors) through the tools, packs it into one tile with pack_uvs, checks density, shares, instances, refusals and undo by numbers, and saves and exports it
---
# T-353 — scenario-pack: the terminal packed through the tools

**Status:** In Progress

**Pri:** P1

**Milestone:** M-44

**Batch:** — (standalone)

**Depends on:** T-350, T-352

**Verify:** server-unit, scenario-replay

## Goal

The milestone's content: the agreed terminal is built and packed through the tools alone. Every claim of the pack is
held by numbers worked apart from the product. The result is saved as a sample and exported as a `.glb` that a game
can load. T-354 adds the frames.

## Scope

- **New scenario** `scenarios/Carve.Scenario.Pack/` (an `ICarveExtension` and an `IScenario`, references to
  `Carve.Debug` and `Carve.Extensibility` only). It joins `Carve.slnx`, and suite `scenario-pack` (regression) joins
  `tests.json`, run by `scripts/run-scenario.ps1 pack`. Add its row to `CLAUDE.md`'s layout table. Stages are classes
  in their own files, in the order of `PackStages.cs`, so T-354 adds frames without editing the build.
- **The model**, the agreed sketch (M-44's file), in metres:
  - `deck`: box x -0.25..0.25, y 0..0.05, z -0.10..0.20;
  - `housing`: box x -0.20..0.20, y 0.05..0.40, z -0.30..0.05;
  - `door_a`: box 0.16 x 0.04 x 0.02 at x 0.02..0.18, y 0.08..0.12, z 0.05..0.07;
  - `door_b`: `instance_of` `door_a`, 0.06 higher (y 0.14..0.18), so it shares its UVs.
  - Built by `primitive` box and `define_part`. One material binds `samples/textures/checker.png` (T-350) as its base
    colour on all three meshes.
- **Before**: each mesh `unwrap`ped alone into [0, 1]. The deck's two end faces (x = -0.25 and x = +0.25) are then
  laid by `project_uvs planar` into the same rectangle, each from its own outward side so neither is mirrored. That
  stack is deliberate.
- **The pack**: `pack_uvs {meshes: [housing, deck, door_a], share: [[deck end -x, deck end +x]]}` at the defaults.
  Checked from `get_mesh` UVs and positions, worked in the scenario:
  - density equal across every island within one texel at 1024 (the door's by numbers, as ruled);
  - no overlap but the share;
  - the share still stacked;
  - `door_b` drawing `door_a`'s UVs;
  - occupancy as reported;
  - every face's UV winding unmirrored;
  - each mesh's face and vertex counts unchanged.
- **`check`**: silent on `housing` and `door_a`. On `deck` exactly one UV-overlap warning, naming the two end faces,
  as ruled. Assert it by name.
- **Refusals that change nothing**:
  - a fixed density too large: `not_fitted` listed, every mesh's UVs equal to before;
  - an unmapped face added to a copy: refused naming it;
  - `door_b` given `uv_offset: [0.5, 0]`: refused naming it, then set back;
  - `uv_offset: [1, 0]`: accepted.
  - Then `undo` of the pack restores every mesh's UVs exactly.
- **Saved and exported**:
  - `samples/terminal-parts.carve`, written and held byte for byte by the scenario;
  - `export` to `game/Content/models/terminal.glb` in the run folder;
  - its `TEXCOORD_0` read back through the engine's loader (`IModelGeometryLoader.Load`) equal to the packed UVs;
  - the door's mesh shared by both instances in the split load.
- **Docs**: name the sample in `guide/uvs.md`'s `pack_uvs` section.
- **Breaks** under `CARVE_PACK_BREAK`, on the scenario side only:
  - `share-ignored` (the scenario omits the share and expects it kept);
  - `density-keep` (calls `keep` and expects even);
  - `offset-allowed` (expects the fractional offset accepted).
  - Each must fail, with a table of the checks it fails.

## Notes

- Decided at M-44's planning (2026-12-18), by the person: the agreed sketch and sizes; a new scenario, not a stage in
  scenario-uvs; the checker PNG in a material for the `.glb`; `check` warns of the deck's intended overlap; the
  door's density held by numbers, since it is under one checker cell.
- Planning probe: about 1.21 m² of surface, so at about 65 % occupancy a UV unit is about 1.36 m and a checker cell
  about 0.17 m. If the run's occupancy or density differs from this by more than a quarter, say so in As built; T-354's
  frame probes rest on it.
- `**Verify:**` cannot name `scenario-pack` until this task adds it to `tests.json`, because `cairn lint` refuses an
  unknown suite. Add it to this line and to T-354's in the same commit that creates the suite.
- Sonnet. Plan for one agent and a continuation. No frames here, so no frame review.
- Shared files: `tests.json`, `Carve.slnx` and `CLAUDE.md` (T-355 may add a suite or project). Only add, and keep
  both sides in a conflict.
- Pins this will likely trip: the sample guards on `samples/` (a new sample needs its own byte check), and
  `verify`'s uncovered-input warning. Ask before changing any existing sample.
