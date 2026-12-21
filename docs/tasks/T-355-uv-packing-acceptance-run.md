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
  - three meshes, unlike T-353's: a crate lid, a hinge strap and a latch plate, with sizes chosen so their unwrapped
    densities differ at least threefold;
  - each unwrapped alone;
  - two faces of the lid meant to share (its two identical end faces), which the brief names by face id.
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
- **A guard fact** in `server-unit`: no served description or help text names "lid", "strap", "latch" or "hinge".
  Use word boundaries that can fail; M-43's guard held backspace bytes and never could. Show it failing once.
- **Evidence** is written at an absolute path given at dispatch (the shared artifacts drive), not only under the
  ignored `artifacts/`.

## Notes

- Decided at M-44's planning (2026-12-18), by the person: an acceptance round, a fresh Sonnet 5.5 agent, with a plant.
- The plant's fix is not printed in any refusal or help (M-36's lesson: a plant whose fix is printed is not met).
- Sonnet, one agent. If round 1 fails on a description gap, fix the description in this task, re-measure it, and run
  round 2 with the same brief and plant. Keep round 1's evidence.
- Shared files: `tests.json` and `Carve.slnx` (T-353). Only add, and keep both sides in a conflict.
