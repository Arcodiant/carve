---
description: >-
  A fresh agent lights a plain room, glazes its window with alpha blend, cuts out its vent with alpha mask and exports it, with carve's tools alone
---
# T-373 — Light and glass acceptance run

**Status:** Open

**Pri:** P1

**Milestone:** M-38

**Batch:** — (standalone)

**Depends on:** T-372

**Verify:** server-unit

## Goal

A fresh agent, given only carve, lights a plain room, glazes its window and cuts out its vent from a brief, saves and
exports it, and the checks by numbers pass on what it made. This follows T-287 (M-43) and T-296 (M-36).

## Scope

- **The round** (`scripts/prepare-light-glass-round.ps1`, files in `scripts/light-glass-round/`): a round folder
  (an absolute path) with `prompt.txt`, `.mcp.json` for carve published from the worktree, and `run-session.cmd` with
  `--model` pinned (default `claude-sonnet-5-5`), `--strict-mcp-config` and `--tools ""` (carve only).
- **The brief:** a plain unlit box room with a window opening and a vent; the agent must light it (at least one point
  or spot light inside), glaze the window with alpha blend, make the vent a cut-out with alpha mask, save and export.
  Write it with the agent's view only; give no fix that a tool's help or error would print.
- **The checks** (`tests/Carve.LightGlassAcceptance.Tests`, reading `CARVE_LIGHT_GLASS_RUN`, skipped when it is
  unset; a `dotnet-closure` input of `server-unit` and its own suite `light-glass-unit` in `tests.json`):
  - the saved file: its version is T-367's; at least one point or spot light inside the room's bounds; the glass
    material `blend` with alpha below 1; the vent's material `mask` with a cutoff;
  - the `.glb`'s JSON: `KHR_lights_punctual` present with the light's type and position; `alphaMode` `BLEND` on the
    glass; `MASK` with an `alphaCutoff` on the vent;
  - the transcript: the pinned model, and carve as the only server;
  - the agent's frames written to the round folder for the person's review, not a pass or fail check;
  - figures to `acceptance/numbers.tsv`.
- **`ReferenceRound`**: the scripted calls that make a reference round. `scripts/run-light-glass-negatives.ps1` passes
  it and fails a handful of breaks (no light, glass left opaque, vent left opaque, vent set to blend instead of mask,
  no export); a break is caught only when its named checks fail; exits 1 otherwise.
- **The guard fact** (as T-287 and T-296): no tool description or `help` text names a piece of the brief. Pick words
  specific to the brief (for example its room's name and the vent's), not generic ones the tools already use, and
  show the guard can fail.
- **The suite.** Add `light-glass-unit` to `tests.json` and to this task's `**Verify:**` line once it exists.
- **The run.** Run the round once, the checks on it, and the negatives; the frames go to the person.
- CLAUDE.md's Layout gains the project's and the scripts' rows.

## Notes

- Decided at planning by Waystone's filter, not the person, to be confirmed or overturned by them: a fresh-agent round
  on T-287's and T-296's pattern. Record it in the As built as the filter's answer.
- The scenario's `render_glb` comparison (T-372) stays; this round does not replace it.
- A run of a real agent fills context fast: plan the round's run and its review as an agent of its own, after the
  checks and negatives are built.
- Check that the brief's plant (if any) can be met with the tools as they are, and that no help text gives it away
  (M-35, M-43).
