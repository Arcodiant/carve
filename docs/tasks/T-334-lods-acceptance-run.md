---
description: >-
  Fresh agents, given only the tools and help, give a part tree three LODs within budget and a collision mesh and export the chain, and the round is checked and reviewed
---
# T-334 — LODs acceptance run

**Status:** In Progress

**Pri:** P1

**Milestone:** M-12

**Batch:** — (standalone)

**Depends on:** T-331, T-332, T-333, T-392

**Verify:** server-unit

## Goal

M-12's acceptance: fresh agents, with only carve's tool descriptions and `help`, give an unfamiliar part tree its LODs
and a collision mesh and export them. T-333's checks pass on their rounds.

## Scope

- **Make the rounds** with `scripts/prepare-lods-round.ps1` into absolute folders outside `artifacts/`, and run
  `run-session.cmd` in each. Three rounds, under T-333's run conditions.
- **Run T-333's checks** on each round, and keep `acceptance/numbers.tsv` and `plant.txt`.
- **A frame review agent** draws each round's LODs with `render {lod, compare: true}` at 512 and 256 (the far size: `render` takes no smaller; the person, 2026-12-21, in T-331), and reports
  whether each LOD still reads.
  - This is a judgement for the person. The tool has no threshold, and none is to be invented here.
- **Report, per round:**
  - pass or fail by check;
  - calls and time;
  - how the plant was met and recovered from;
  - every place the descriptions or `help` misled the agent.

  Each misleading text is filed as a task or bug off-milestone, unless the fix fits in a description already under
  review.

## Notes

- **A real run:** this fills an agent's context fastest, so it is a task of its own (planning rule).
- **Do not change a check, the brief or the start model between rounds** without asking. A round that fails is
  reported as it is (M-19, M-42).
- The person reads the comparison frames and rules on the result, and on whether the rounds count. Nothing here
  decides it.
