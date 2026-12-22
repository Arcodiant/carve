---
description: >-
  scenario-pack builds the terminal (housing, deck, two instanced cassette doors) through the tools, packs it into one tile with pack_uvs, checks density, shares, instances, refusals and undo by numbers, and saves and exports it
---
# T-353 — scenario-pack: the terminal packed through the tools

**Status:** Done

**Pri:** P1

**Milestone:** M-44

**Batch:** — (standalone)

**Depends on:** T-350, T-352

**Verify:** server-unit, scenario-replay, scenario-pack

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

### As built

Built by one agent on Sonnet 5.5. `scenarios/Carve.Scenario.Pack/` (stages as classes, in the order of `PackStages.cs`: `BuildStage`, `PackStage`, `CheckStage`, `RefusedStage`, `SavedStage`, `ExportStage`; `PackWorld.cs` has the mesh reader and the break switch), `tests/Carve.PackLoad.Tests` (the `TexCoord` read-back and the split load) and `scripts/run-pack-scenario.ps1` (scenario, then those checks, as the room's does; the suite runs this, not `run-scenario.ps1 pack` alone, which also works). `samples/terminal-parts.carve` (version 13, texture `textures/checker.png`) is held byte for byte by the scenario and by a new `GeneratedFileTests` check; the generic sample theory skips it by name. Suite `scenario-pack` in `tests.json`, rows in `CLAUDE.md`, a sentence in `guide/uvs.md`. No product change: `pack_uvs` needed no fix. Suite run time: about 10 s on a queued run (a few seconds of scenario, then the three load checks), `resources: cpu`.

**Stages, in order.** (1) Build: three `primitive` boxes (`deck` centre [0, 0.025, 0.05] size [0.5, 0.05, 0.3]; `housing` centre [0, 0.225, -0.125] size [0.4, 0.35, 0.35]; `door_a` centre [0.10, 0.10, 0.06] size [0.16, 0.04, 0.02]), `define_part` `door_a` keep and `door_b` (`instance_of door_a`, translation [0, 0.06, 0], keep), material `checker` on every face, all 12 edges of each box marked seam and `unwrap` (6 islands each, so 18 islands), then `project_uvs planar` of the deck's end faces, each from its own side (`-x`, `+x`), `into [0, 0, 0.3, 0.05]`. (2) Pack: `pack_uvs {meshes: [housing, deck, door_a], share: [[deck end -x, deck end +x]]}` at the defaults. (3) `check`. (4) Refusals and undo. (5) Save and byte compare, reopen. (6) Export to `game/Content/models/terminal.glb`, and `packed-corners.tsv` (every live face corner's world position and UV) for the load checks.

**Numbers T-354 rests on** (measured, 1024 tile): density 875 texels/m (one UV unit is 1.170 m); occupancy 0.8695 (the planning probe said about 65 %: this is a third higher, so the probe's 1.36 m unit and 0.17 m cell were off); the checker PNG is 256 px with 32 px cells, so one cell is 0.125 of a UV unit, 0.146 m, 128 texels at 1024 (a cell is 64 px of a 512 tile, 32 of a 256 one). The door's 0.16 m edge is 140 texels, about 1.1 cells. Every edge of every face is within 0.000 texels of density x metres (one texel is allowed). Face ids it needs: deck end faces are **4 (x = -0.25) and 5 (x = +0.25)**; every box's faces are 0 to 5 in `primitive`'s order. 18 islands, one share group. After the pack no two faces overlap but the deck's 4 and 5, which fill one rectangle and wind alike; `check` is silent on housing and door_a and gives deck exactly one warning, `faces[4]` with `faces[5]` ("UVs overlap"). All mesh counts are 8 vertices and 6 faces and positions are unchanged.

**Refusals and undo.** Density 3000: tool error `cannot be placed`, `not_fitted`, `the largest density that fits is`; UVs byte equal to before. An unmapped face (a 7-face copy of the deck whose face 6 has no UVs): refused naming `meshes['deck_copy'].faces[6]`, `no UVs`. `door_b` `uv_offset [0.5, 0]`: refused naming `parts['door_b'].uv_offset` and `whole units`; `[1, 0]` accepted. Then seven `undo`s (copy mesh 2 steps, its delete, the .5 offset, back to 0, `[1, 0]`, the accepted repack) leave the first pack's UVs, an eighth restores every mesh's UVs exactly to the pre-pack state, and the same call again reproduces the first pack's UVs (deterministic). `get_mesh door_b` is a tool error ("is an instance of 'door_a'"), so door_b drawing door_a's UVs is held by `instance_of` and an offset of none, not by reading its UVs.

**Breaks** (`CARVE_PACK_BREAK`, scenario side only; each fails a table of checks, run and seen): `share-ignored` fails 7 (overlap, rectangle, share group, occupancy, both `check` deck lines, sample bytes); `density-keep` fails 3 (edge texels, the door's density, sample bytes); `offset-allowed` fails 1 (the fractional offset is refused, not accepted). A byte mismatch against the sample is noted, not thrown, so a table lists every failed check.

**Checked:** `cairn task T-353 verify` (server-unit, core-unit, scenario-replay, scenario-pack and the rest). **Not checked:** frames (T-354's), the glb's checker texture drawn in a viewer, the break runs through `verify` (run by hand, once each). The `TexCoord` comparison is against `get_mesh`'s UVs written as the shortest round-trip floats, equal at four decimals.

**RV-185 (Sonnet 5.5):** `PackLoadTests` parses `packed-corners.tsv` with `InvariantCulture`, as `ExportStage.cs` writes it. `PackStage`'s door line (stated within 1 texel per metre, held within 2.5) is dropped: one texel of rounding on the door's 0.16 m edge is 6 texels per metre, and the every-edge check (worst edge within 1 texel) already holds the door. Not rerun: the `density-keep` break's failing table, which lost this line.
