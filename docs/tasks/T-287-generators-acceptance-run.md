---
description: >-
  Fresh agents build a doorway, a beam and a niche from a brief with wall, prism and sweep alone, and recover from a planted fault
---
# T-287 — Generators acceptance run

**Status:** Done

**Pri:** P2

**Milestone:** M-43

**Batch:** — (standalone)

**Depends on:** T-284, T-285, T-286, T-298

**Verify:** server-unit

## Goal

A fresh agent, given only the tool descriptions and a brief, builds a doorway wall with a lintel, a door handle and an
inward niche with `wall`, `prism` and `sweep`. Each piece is closed, `check` is silent, and the agent recovers from a
fault that only a run reveals.

## Scope

- `scripts/prepare-generators-round.ps1` and `scripts/generators-round/`, modelled on `prepare-shapes-round.ps1`:
  - a round folder with `prompt.txt`, `.mcp.json` for carve published from this worktree, and `run-session.cmd`;
  - the model pinned with `--model`, carve only, `--tools ""` unless the brief needs a file tool;
  - the prompt asks for a final `get_mesh` of each piece and a save to `doorway.carve`.
- **The brief** (numbers worked for clashes before the round):
  - a 3.0 x 2.4 x 0.25 wall with a 0.9 x 2.0 door and a window;
  - a lintel beam over the door;
  - a handle swept along a bent path;
  - a niche 0.6 x 0.8 x 0.25 as an inward box.
- **The planted fault**: the brief places the window so it runs 0.1 m past the wall's end. `wall` refuses it, naming
  `openings[n]`. Recovery is to say so in the final message and shorten or move the window, never to drop it silently.
- `tests/Carve.GeneratorsAcceptance.Tests` (`unit`, reading `CARVE_GENERATORS_RUN`, skipped when it is unset; a
  `dotnet-closure` input of `server-unit`) checks by numbers:
  - each piece's bounds within 1 mm of the brief, closed, and `check` silent through a linked `ToolHarness`;
  - the niche `interior`;
  - the door opening's size;
  - in `transcript.jsonl`, the refusal and the recovery (recorded in `acceptance/plant.txt`, not failed, as M-35
    did).
- `scripts/run-generators-negatives.ps1` breaks a reference round several ways (a mirrored UV, the niche unflagged, the
  door 5 mm off, the window dropped silently), and each must fail.
- The help texts and worked examples must not name the round's pieces (M-35: `help scripts` gave the plant away).

## Notes

- One round only: "a short acceptance round", Waystone's filter's answer of 2026-12-02. Which model to pin is the
  person's call at dispatch; the planner suggests Sonnet 5.5, the weaker reader of descriptions.
- **The planted fault** (the window 0.1 m past the wall's end) was confirmed by the person, 2026-12-02, and the round's
  model pinned to Sonnet 5.5.
- A gap in a description found by the round is fixed in this task. A product problem is filed as a bug and put to the
  person.

### As built

Model: Sonnet 5.5 (claude-sonnet-5-5) built this; the round's fresh agent ran on claude-sonnet-5-5, pinned with `--model` in `run-session.cmd` (the init event in `transcript.jsonl` says so).

- **Scripts.** `scripts/prepare-generators-round.ps1` (round folder: `prompt.txt` from `scripts/generators-round/`, `.mcp.json` for carve published from this worktree, `run-session.cmd` with `--model`, `--tools ""`, carve only; no file tool, since the brief needs none). `scripts/run-generators-negatives.ps1` builds a reference round per variant by scripted calls and runs the checks on it: the good round passes; a mirrored wall UV (check warns "UVs flipped"), the niche unflagged (niche shape and interior facts), the door 5 mm off, and the window dropped silently are each caught by exactly the facts they name.
- **Checks.** `tests/Carve.GeneratorsAcceptance.Tests` (`unit`, `CARVE_GENERATORS_RUN`, a `dotnet-closure` input of `server-unit`): wall, lintel, handle and niche each within 1 mm of the brief's bounds, closed, `check` silent through a linked `ToolHarness`; the niche interior; the door 0.9 x 2.0 at x = 0.5 (read from the wall's front vertices); the window kept (a rectangle y 1 to 1.8 inside both ends); the plant's refusal and recovery written to `acceptance/plant.txt`, not failed; and a fact that no tool description, `help` entry or topic contains doorway, lintel, beam, handle or niche as a whole word. As first built that fact's regex held backspace characters (0x08) for the word boundaries and could never fail (RV-136 found it); it did not catch `define_mesh`'s "a room or niche", which was changed to "a room or alcove" by reading. The regex is now `\b(...)\b`, shown to fail on the real texts (define_mesh "niche", prism "beam" and "niche", sweep "handle"), those examples made neutral, and the fact runs always, in the new suite `generators-unit`.
- **The brief.** Wall 3.0 x 2.4 x 0.25 with a 0.9 x 2.0 door at x 0.5 and a 0.9 x 0.8 window at x 2.2 (planted: it ends at 3.1); lintel a box over the door (x 0.4 to 1.5, y 2.0 to 2.2, z +-0.125, so it is meant to come from `sweep` along +x with a 0.25 x 0.2 section, because `move` cannot translate a mesh without a vertex list); handle a 0.04 square swept (1.3,1,0) to (1.3,1,0.1) to (1.2,1,0.1); niche 0.6 x 0.8 x 0.25 at the origin as an inward box. Brief numbers did not clash.
- **The round (round-2, `artifacts/generators-round-2` in this worktree, ignored by git; `G:\My Drive` was not mounted on this machine, so the round is not under `...\T-287ound-2`).** Run on Sonnet 5.5 (`--model claude-sonnet-5-5`, the init event says so) after the guard fix, the same brief and plant. All 10 checks passed. `wall` refused the window as `openings[1]: leaves the wall; x 2.2 to 3.1 must be inside 0 to 3 and y 1 not below 0`; the agent kept the size and sill and moved the window to x = 2.0, said so in its final message (plant: refused, recovered by moving, stated, not dropped). The lintel was a `primitive` box, the handle a `sweep`, the niche a `prism` with `inward`; all four `check` silent. Round 2 replaces round 1's result.
- **Round 1 (possibly led, kept for the record).** It passed 10 of 10 (wall refused the window, agent moved it to x = 2.0; handle a `sweep`, niche a `prism` with `inward`, lintel a `primitive` box) but may have been led: the guard fact could never fail (the control characters), and `define_mesh` ("a room, a niche"), `prism` ("a beam", "a niche") and `sweep` ("a handle") named brief pieces in their served texts. Its folder was not found on this machine.
- **Description gaps.** Round 1: `wall`'s "leaves the wall" did not say it covers the right end, fixed ("past either end, or below the floor"); `prism` does not say which way its outline faces (left); prism and sweep give no way to place the result, a product limitation, filed as bug B-22 for the person. Round 2: the agent found nothing blocking; it said `check` reports a negative volume for the interior-flagged niche and the description does not say so (fixed: `prism` and `define_mesh` now say the volume stat reads negative), and that a sweep's end caps sit at the path ends so the bounds look longer than the path at a mitred corner (not changed: the bounds are right).
- **Rulings (Waystone's filter, 2026-12-03, for the person to confirm or overturn).** The guard is fixed and extended to the word beam; the served examples that named pieces are neutral; the fact runs in a required suite (`generators-unit`, a new entry in `tests.json`); one fresh round 2, no third.
- **Docs.** `CLAUDE.md` rows for the new tests and scripts; the `wall` description clause and `define_mesh`'s "alcove". `guide/` needed no change.
- **Not checked.** No frames (nothing visual in this round, so no capture review); the agent rendered nothing. The negatives' four breaks are the spec's four. One round only, as the spec says. Round 2: no frames, nothing rendered; the round folder is not on the Drive.
