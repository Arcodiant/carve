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
