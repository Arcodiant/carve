---
description: >-
  A fresh agent gives three separately unwrapped meshes one shared UV tile at even density with pack_uvs, keeping a named share and finding a planted accidental overlap
---
# T-355 — UV packing acceptance run

**Status:** In Progress

**Pri:** P2

**Milestone:** M-44

**Batch:** — (standalone)

**Depends on:** T-351, T-352

**Verify:** server-unit

## Goal

A fresh agent, given only the tool descriptions and a brief, packs three separately unwrapped meshes into one shared
tile at even density. It keeps two named faces stacked, and it finds and fixes an accidental overlap that only the
pack's report or the uvs look reveals.

## Scope

- **The round's model**, prepared by `scripts/prepare-pack-round.ps1` into the round folder as a `.carve` file:
  - three meshes, unlike T-353's: a crate panel (not a lid, see Notes), a hinge strap and a latch, with sizes chosen so their unwrapped
    densities differ at least threefold;
  - each unwrapped alone;
  - two faces of the panel meant to share (its two identical end faces, laid on each other in the start file), which the brief names by face id.
- **The plant**: on the strap, two faces laid by `project_uvs` over each other by mistake. The brief does not mention
  it, and no description or help text names it. The agent must find it from `pack_uvs`'s `input_overlaps` or the uvs
  look, and decide that it is accidental. It is then packed apart, which needs no action, but the agent must say so.
  Alternatively it re-lays the strap first. Either passes if reported.
- **Run conditions**:
  - `claude -p` pinned `--model` Sonnet 5.5;
  - `--allowedTools "mcp__carve__*"` and `--tools ""`;
  - carve from this branch's Release publish.
  - The brief asks for: one tile at 1024, even density, the named share kept, the result saved and exported, and a
    short report of what the pack found.
- **Checks** (`tests/Carve.PackAcceptance.Tests`, run on the round folder): the saved file's three meshes in one tile
  with no overlap but the share; density equal within one texel at 1024; the share stacked; the export's `TEXCOORD_0`
  equal to the saved UVs; the report naming the planted overlap.
- **A reference round and negatives**: a scripted reference passes every check, and four negatives fail exactly the
  checks they name (share dropped, `keep` used, unwrapped instead of packed, overlap unreported), by
  `scripts/run-pack-negatives.ps1`.
- **A guard fact** in `server-unit`: no served description or help text names "panel", "strap", "latch" or "hinge".
  Use word boundaries that can fail; M-43's guard held backspace bytes and never could. Show it failing once.
- **Evidence** is written at an absolute path given at dispatch (the shared artifacts drive), not only under the
  ignored `artifacts/`.

## Notes

- The round's piece is a **panel**, not a lid: `define_mesh`'s worked example and `project_uvs`'s description already say "lid", so a guard on it could not pass. Chosen by Waystone's filter (not the person's answer; to confirm or overturn) over rewording those two texts.
- Decided at M-44's planning (2026-12-18), by the person: an acceptance round, a fresh Sonnet 5.5 agent, with a plant.
- The plant's fix is not printed in any refusal or help (M-36's lesson: a plant whose fix is printed is not met).
- Sonnet, one agent. If round 1 fails on a description gap, fix the description in this task, re-measure it, and run
  round 2 with the same brief and plant. Keep round 1's evidence.
- Shared files: `tests.json` and `Carve.slnx` (T-353). Only add, and keep both sides in a conflict.

### As built

Built by one agent on Sonnet 5.5 (checkpoint 1 of 2: the round, the checks, the reference and the negatives; the real `claude -p` run is still to come).

- `scripts/prepare-pack-round.ps1`, `scripts/pack-round/{prompt.txt,start.carve}`, `scripts/run-pack-negatives.ps1`, `tests/Carve.PackAcceptance.Tests` (suite `pack-unit`, also an input of `server-unit`).
- **start.carve** (made by `ReferenceRound.Make_the_start_file`, `CARVE_PACK_MAKE_START`): `panel` 0.8 x 0.1 x 0.5, `strap` 0.4 x 0.02 x 0.05, `latch` 0.06 x 0.03 x 0.04, each unwrapped alone (so each fills the whole tile; densities per metre of tile are threefold apart, a unit test holds it). The panel's end faces 4 and 5 are `project_uvs` planar `+x` into one rectangle (the deliberate share); the strap's faces 2 and 3 are `project_uvs` planar `+y` into one rectangle (the plant).
- **What `share` means** (found by the first reference round failing): the group keeps the input layout and moves together, so the faces have to be stacked in the file already; unstacked ones stay apart. The brief therefore says the two end faces are stacked on purpose.
- **Checks** by own arithmetic, not `pack_uvs`'s: no overlap but the share, density `1024 * sqrt(uv area / area)` within 1 texel per metre, share stacked (99%), glb `TEXCOORD_0` set equals the saved UV set, final message names the strap, "overlap" and faces 2 and 3, paths under the folder, init event.
- **Reference and negatives**: `pwsh scripts/run-pack-negatives.ps1` passes the good round (702.00 texels per metre on every face) and each of the four breaks fails exactly the checks it names (share-dropped: stacked; keep: density; unwrapped: overlap, density, stacked; overlap-unreported: report).
- **Guard** shown failing once by adding `plates?` to the pattern (`help tool define_mesh: plate`), then restored.
- **Observed**: with every mesh unwrapped alone each fills the tile, so `pack_uvs`'s `input_overlaps` lists dozens of cross-mesh pairs and the strap's 2-3 pair is one among them; the agent has to pick it out.
- The panel naming is the filter's answer, recorded above.

### Hand-off

Done: everything above, committed and verified. Left: run the round (`scripts/prepare-pack-round.ps1 -Round "G:\My Drive\artifacts\carve\M-44\T-355\round-1"`, then `run-session.cmd`, then `CARVE_PACK_RUN=<round> dotnet test tests/Carve.PackAcceptance.Tests`), a frame check of the agent's uvs looks if any, round 2 on a description gap with the same brief and plant, the numbers and result in `### As built`, `finish`. Not checked: the fresh agent's behaviour, whether `claude -p` with `--tools ""` and `mcp__carve__*` runs as the other rounds did, glb `TEXCOORD_0` from a real export with a skin or materials.
