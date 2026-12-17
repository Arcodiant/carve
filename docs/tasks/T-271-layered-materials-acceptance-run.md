---
description: >-
  Fresh agents layer the wrench's material from the tool descriptions alone, then change one layer without touching the others
---
# T-271 — Layered materials acceptance run

**Status:** In Progress

**Pri:** P2

**Milestone:** M-30

**Batch:** — (standalone)

**Depends on:** T-270

**Verify:** server-unit

## Goal

Fresh agents, from the tool descriptions alone, layer the wrench's steel material in one session (paint, dirt from
occlusion). Then, resumed with a second brief, they change one layer without touching the others.

## Scope

- **Round folder** (`scripts/prepare-layers-round.ps1`, as `prepare-weathering-round.ps1` does it):
  - `samples/wrench.carve` with UVs and a plain steel material;
  - `breakup.texgraph`;
  - `prompt.txt` (brief 1: paint the steel faces' visible sides a colour, leaving the jaws bare, by `select`; dirt in
    the crevices from occlusion; the grip untouched; save) and `prompt-2.txt` (brief 2, resumed: change the paint
    colour only; save as a second file);
  - `.mcp.json` for carve and patina published from the worktree, and `run-session.cmd`, with `--model
    claude-opus-5-5` pinned, both servers' tools allowed and no file tools (`--tools ""`).
- **Checks** (`tests/Carve.LayersAcceptance.Tests`, reading `CARVE_LAYERS_RUN`, skipped when it is unset):
  1. both files are version 12 and open with no warning;
  2. the steel material has a layer whose mask has a `faces` or `group` term and one with an occlusion term;
  3. between the two files, only the paint layer's colour changed: every other layer and the base are equal by value;
  4. the flattened texels outside the paint mask are byte-equal between the two files;
  5. the grip's texels match the starting file's;
  6. no file tool and nothing outside the two servers was called.

  Numbers go to `acceptance/numbers.tsv`.
- **Negatives** (`scripts/run-layers-negatives.ps1`): a reference round passes, and breaks each fail:
  - the dirt baked into the base;
  - the paint edit made by redefining the whole material;
  - an edit that moves the dirt;
  - the grip painted;
  - a file tool used.
- Rounds: run one, have a review agent open the frames, and the person rules the margins. A product fault becomes a
  bug fixed before the next round.

## Notes

- Read M-30's **Decided at planning (2026-12-01)** in `docs/milestones/M-30-layered-materials.md` first: every
  decision there binds this task. A rule it does not settle, or a check this task would loosen, goes back to the
  person rather than landing (CLAUDE.md, *Ask, don't land*).
- Re-measure every tool description this task touches against the 3,686 cut (`HelpToolTests`): `define_material`
  and `render` are within about 100 characters of it today, so new text goes to the tool's `Reference` (`help`).
- Conditions are the person's (2026-12-01): the wrench, two briefs resumed in one session, Opus 5.5 pinned, carve and
  patina, no file tools.
- Fix the checks and their statistics before round 1, against the reference and the negatives (M-29). Call the
  tools at planning as a fresh agent will, and keep the help text clear of the round's own names (M-35).
- Plant nothing the descriptions foresee. This round plants nothing: its test is the second brief.

### Hand-off

By Claude Opus (claude-opus-5-5), at the checkpoint "checks and negatives verified, round 1 still to come" (58 tool calls).

**Done (committed):**

- `scripts/prepare-layers-round.ps1` and `scripts/layers-round/prompt.txt`, `prompt-2.txt`: the round folder holds `wrench.carve`
  (`samples/wrench.carve` with a plain `steel` material, `#A9ADB3`, metallic 1, roughness 0.35, on its steel group; written as version 6,
  the version carve itself writes for such a model), `breakup.texgraph`, the two briefs, `.mcp.json` (carve and patina published Release
  from the worktree into `%TEMP%\carve-m30-t271`) and `run-session.cmd` (`--session-id`, then `--resume` of the same id for brief 2;
  `--model claude-opus-5-5`, `--allowedTools "mcp__carve__*" "mcp__patina__*"`, `--tools ""`, `--strict-mcp-config`).
- `tests/Carve.LayersAcceptance.Tests` (in `Carve.slnx`; new `layers-unit` suite in `tests.json`, and an input of `server-unit`):
  `LayersAcceptanceTests` (regression tier, `CARVE_LAYERS_RUN`), the six checks, numbers to `acceptance/numbers.tsv`:
  1. both saved files are version 14 (`CarveFile.LayersVersion`) with no warning;
  2. the steel material has a layer with a faces or group term and one with an occlusion term (both files);
  3. base equal by value (the material with its layers cleared), the same layer names in order, the same face ids per layer, exactly one
     layer changed, it is the paint (faces/group term, no map), equal once given the new colour, and the colour did change;
  4. both files' steel flattened (`LayerFlatten.Rgba`, at the larger `SizeOf`), every slot, byte-equal on every texel where the paint's mask
     (`LayerMaskBake.Image`, in both files) is 0;
  5. the grip (start file's group `rubber`, 14 faces), per face its material by value or its colour, and for a flattened material the
     flattened texels under the grip's faces, equal to the start file's, for both saved files;
  6. transcript: two `system/init` records, both `claude-opus-5-5`, one `session_id`, a tool call in each brief, and no tool call outside
     `mcp__carve__`/`mcp__patina__` (strict: the T-168 "a refused attempt passes" ruling is not carried over, as the spec says "called"
     and `--tools ""` leaves nothing to refuse).
  `ReferenceRound` (unit): builds a reference round through carve's real tools (`ToolHarness`): `open`, `get_mesh {}`, `select
  {"kind":"faces","where":"max.z < -0.015"}` for the drive crossed with get_mesh's steel group (select names no group), `define_layer`
  paint (faces, 52 ids), `define_layer` dirt (multiply, occlusion 32 rays reach 0.02 range 0.6..0.95 inverted, breakup `grime`), `save`;
  brief 2 `get_mesh {"include":["materials"]}`, `define_layer` paint with a new colour, `save`. And a test that no description, help entry
  or topic names `square drive`, `grip`, `repaint*` or `wrench-layered` (plain `drive` hits "another drive" in path rules; `wrench` and
  `steel` are in `get_mesh`'s B-10 examples, older content, so not banned).
- `scripts/run-layers-negatives.ps1`: run, all caught (185 s): good passes; dirt-in-base fails 2; **redefined** (brief 2: both layers
  deleted, `define_material` with roughness left out, both layers added back with the new colour) fails 3 and 4; dirt-moved (reach 0.04)
  fails 3 and 4; grip-painted (steel and the paint's faces on the grip) fails 5; file-tool (a Bash call) fails 6. Reference numbers: 316644 of
  1048576 texels outside the paint mask, 0 differ; 731932 texel-slots change inside.
- `cairn task T-271 verify`: every suite passed (clean-tree failed before this commit).

**Readings to put to the caller / person:** the spec's brief says "leaving the jaws bare", but the wrench is a ratchet with no jaws; the
brief says "the square drive" (its working end). The negative "redefining the whole material" is built as above, since `define_material`
alone now keeps the stack.

**Left:** round 1 (`prepare-layers-round.ps1 -Round artifacts\T-271\round-1` or the G: folder if `Test-Path G:\`; then `run-session.cmd`),
the checks on it, renders of both saved files for a review agent (no frames exist yet: the checks make none), margins/review to the person,
`### As built`, finish. No `### As built` yet. No user-doc change needed (no tool or help text touched).
