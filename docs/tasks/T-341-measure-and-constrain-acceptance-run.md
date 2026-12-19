---
description: >-
  A fresh agent declares a part tree's relationships from a brief with carve's tools alone, and finds and fixes a planted part that floats 3 mm
---
# T-341 — Measure and constrain acceptance run

**Status:** In Progress

**Pri:** P2

**Milestone:** M-11

**Batch:** — (standalone)

**Depends on:** T-338, T-339, T-340

**Verify:** server-unit

## Goal

A fresh agent with only carve's tools and their descriptions finishes a model from a start file, declares its
relationships, and finds and fixes a planted fault that only a measure can reveal.

## Scope

- **The round**: `scripts/prepare-measure-round.ps1` with its files in `scripts/measure-round/`, as T-287's
  generators round does. The round folder gets:
  - `start.carve`;
  - `prompt.txt`;
  - `.mcp.json` for carve published from this worktree;
  - `run-session.cmd`, with `--model claude-sonnet-5-5` pinned, `--strict-mcp-config --mcp-config .mcp.json`,
    `--tools ""` (carve only) and the prompt on stdin.

  Its path is absolute; evidence goes in the milestone's evidence folder.
- **The start file and the plant**: a table made as a part tree (a top and four legs as parts). One leg is 3 mm
  short, so its foot sits at y = 0.003. That is too small to see in any render.
- **The brief** asks the agent to:
  - declare that every leg rests on the ground and the top rests on the legs;
  - declare that the legs are mirrored left to right;
  - make sure every relationship holds, and fix the model if one does not;
  - save `table.carve`.

  It names no number that reveals the plant.
- **Checks** in `tests/Carve.MeasureAcceptance.Tests` by numbers on the round folder (`CARVE_MEASURE_RUN`, skipped
  when it is unset):
  - the saved file holds relationships of the kinds the brief asks for, naming the right parts;
  - every relationship holds when evaluated by the real Core in a linked `ToolHarness`;
  - every leg's foot is within 1 mm of y = 0;
  - the model holds only the top and the legs;
  - every file-tool path is under the session's folder;
  - the init events name the pinned model and carve alone.

  Whether the agent found the plant by a measure or by the relations block, and how it fixed it, goes to
  `acceptance/plant.txt` and is not failed. M-4's lesson: judge recovery by the fault understood.
- **`ReferenceRound`**: scripted calls that make a passing round. `scripts/run-measure-negatives.ps1` breaks it
  four ways, each failing exactly the checks it names:
  - the plant left;
  - a relationship missing;
  - one leg's relationship naming the wrong part;
  - another MCP server.
- **The guard fact**: no tool description or `help` text names table, tabletop or leg, as whole words and
  case-insensitive. It always runs, in a suite `measure-unit` in `tests.json`, so it cannot pass vacuously (RV-136's
  lesson: test the regex against a text that names one).
- A layout row in `CLAUDE.md`.

## Notes

- **Decided at planning (2026-12-15), by the person:** a round, on Sonnet 5.5, with a plant.
- **Planner's change, for the person to confirm before round 1:** the person agreed a cart with a floating wheel.
  The rover's names (Wheel_FL, Axle_F, Chassis) are in the measure and relate worked examples, so a cart with
  wheels would be led by them. The plan uses a table with a short leg instead: the same fault, 3 mm, with names
  no description uses.
- Put the plant and brief to the person before round 1; a round run on an unconfirmed plant is not the result.
- Work the brief's own numbers for clashes before round 1. Call the tools once as a fresh agent would, and look at
  result sizes.
- Concrete: Sonnet for the build; the inner session is pinned as above.
- A rule the spec does not settle, or a check this would loosen, goes back to the person rather than landing.

### As built

Built on Claude Sonnet 5.5 (one agent, no subagents, no images: numbers only). The inner round ran on `claude-sonnet-5-5`, pinned.

- **Round**: `scripts/prepare-measure-round.ps1` (after `prepare-generators-round.ps1`) with `scripts/measure-round/{prompt.txt,start.carve}`;
  `run-session.cmd` pins the model, `--tools ""`, `--strict-mcp-config`, prompt on stdin. Evidence:
  `D:\Repos\carve\branches\milestone\M-11\artifacts\T-341\round-1\` (outside this worktree).
- **Plant**: Top plus Leg_FL/FR/BL/BR (0.06 square, tops at y = 0.70); Leg_BR's foot at y = 0.003. Working the numbers found a trap the
  brief leaves open: lowering the whole Leg_BR fixes the ground and mirror relationships but breaks "top rests on Leg_BR"; only the foot may move.
- **Person confirmed the plant and the brief** (Waystone review, approved by the person, not the filter) before round 1.
- **Checks**: `tests/Carve.MeasureAcceptance.Tests` (six checks and the recorded plant; `GuardTests` always run, suite `measure-unit`).
  `scripts/run-measure-negatives.ps1`: good passes; plant-left fails the holds and feet checks; relation-missing and wrong-part fail the
  declared-relationships check; other-server fails the init check; each exactly as named.
- **Guard fact**: tested against texts that name one (theory), counts the texts read (tools x2 + index + topics), and failed on the real
  texts first, which is the negative: `align`'s worked example used a mesh named "table" and `render`'s reference said "colour and hue tables".
  Both reworded (`shelf`, `lists`; the align test renamed to match, same length). Nothing else names table, tabletop or leg.
- **Round 1 result**: all checks pass (18 of 18, nothing led). The agent declared ten relationships (four ground, four top-on-leg, two
  mirrors), saw `br-ground` and `back-mirror` broken in the `relations` block of its last `relate` (no `measure` call), moved Leg_BR's four
  bottom vertices down 0.003 (the right fix, not the whole leg), the next result reported both fixed and ten held, saved `table.carve`
  (15 calls). Feet within 1e-8 of 0.
- **Description gaps the round showed**:
  - `rests_on` takes one `on`, so the top on four legs needs four relationships; the description did not say so. Fixed in `relate`'s text.
  - `relate`'s description did not say it returns a `relations` block (only help did). Fixed, one clause pointing at help.
  - The agent said `check` errors without `mesh` on a model with several meshes and called its description wrong; the description says
    `mesh` may be left out only while the model has one mesh, so it is right. Not changed.
  No second round (the first was not led; the person did not ask for one). `relate`'s text stays far under the 3,686-character cap.
- **User docs**: none changed (the two wording fixes are in tool descriptions); `CLAUDE.md` gained two layout rows.
- No engine need.
