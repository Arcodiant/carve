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

### As built

By Claude Opus (claude-opus-5-5).

- **Check 1 reads version 14:** it reads `CarveFile.LayersVersion`, 14 on this branch where the spec says 12. The format has moved on since
  planning; the check is no looser.
- **Filter's rulings (Waystone's filter, 2026-12-17; not the person's):** (1) the brief's "leaving the square drive bare" stands in for the
  spec's "the jaws": the sample is a ratchet, and "jaws" was a slip about the model. (2) Check 6 is strict ("was called"); T-168's
  refused-attempt rule does not carry over, since `--tools ""` leaves nothing to refuse. (3) The help-text test bans `square drive`, `grip`,
  `repaint*`, `wrench-layered` and allows `wrench` and `steel`, since the briefs say both. Rulings 2 and 3 are code comments (cf170c3d).
- **Round 1 (all six checks pass):** G: is absent, so the folder is the worktree's ignored `artifacts\T-271\round-1` (`acceptance\numbers.tsv`,
  `transcript.jsonl`, `frames\`). The session exited 0 and the servers it started exited.
  - Numbers: both files version 14, 0 warnings; layers `paint (mix, faces)` and `dirt (mix, occlusion, breakup)` in both; changed layer
    `paint #1F4E8C -> #A3241C` only; flattened at 256: 26223 of 65536 texels outside the paint mask, 0 differ in either slot, 39313
    texel-slots changed inside; the grip (14 faces, colour-only) equal in both files; 2 inits, both claude-opus-5-5, 1 session, 16 calls in
    brief 1 and 6 in brief 2, 0 outside carve and patina.
  - Transcript: `help define_layer` first, then `get_mesh` (groups, materials, face_materials) and a face-labelled render. It found the drive
    as steel faces 100-105 and picked the paint faces with `select {"where":"id >= 14 and id <= 65"}`, an id range read off the groups
    rather than a geometric query. It read `breakup.texgraph` through patina. The first dirt try (occlusion 0.3..0.85) gave an almost empty
    mask, which it saw in `render show:"mask"` and widened to 0.7..0.97. It checked the shaded views and saved. Brief 2: the resumed session
    starts fresh server processes (each `claude -p` invocation does), so its first `define_layer` was refused ("the model has no
    materials"); it reopened `wrench-layered.carve`, read the layer back, redefined `paint` with only the colour changed (restating mode,
    opacity and mask) and saved. Not a product fault: the refusal told the agent what was wrong.
  - Frames (made by a scratch script in `%TEMP%` against the round's carve.exe): shaded, paint alone and dirt mask for each file, as a 2x2
    sheet (front, back, both zoomed 3x on the head). The two dirt-mask frames are byte-identical. Review agent: the paint covers the steel
    and leaves the drive bare; the grip is untouched; the dirt sits in the crevices with the breakup speckle; only the paint colour differs.
    Caveat: the dirt is faint in the shaded views (the agent's narrow range). The bare disc and protruding block are the colour-only
    `dark`/`red`/`black` groups, not steel (steel is 14-65 plus 100-105), so correct.
- **The person's answer (2026-12-18, through `mcp__waystone__review`; not the filter's):** approved, no notes, on five frames
  (`1-layered-shaded`, `1-layered-paint`, `1-layered-dirt-mask`, `2-repainted-shaded`, `2-repainted-paint`). The question named the
  faint-dirt caveat and recommended approval, so the faint dirt is accepted.
- **No bugs filed.**
- **Uncovered round scripts:** `scripts/prepare-layers-round.ps1`, `scripts/run-layers-negatives.ps1` and `scripts/layers-round/prompt*.txt`
  stay out of every suite's inputs, as the weathering round's (`prepare-weathering-round.ps1`, `run-weathering-negatives.ps1`,
  `scripts/weathering-round/*`) do: no test reads them; they are run by hand for a round, and `layers-unit` checks the round's output, not
  the scripts.
