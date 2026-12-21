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

### As built

One agent, Claude Sonnet 5.5 (claude-sonnet-5-5), 2026-12-21. Three rounds, each a fresh session from `scripts/prepare-lods-round.ps1` and `run-session.cmd` (model pinned `claude-sonnet-5-5`, carve only), run side by side (one published server, separate round folders; no collision seen). The brief carries the sentence "Every LOD must still read as the same windmill from the distance it is meant for." Nothing was changed between rounds; no round was rerun. Rounds, checks' output (`acceptance/numbers.tsv`, `plant.txt`), transcripts and frames are in `G:\My Drive\artifacts\carve\M-12\T-334\round-1` to `round-3` (the server's binaries left out).

**Per round (all three the same shape):** T-333's checks: 23 of 23 pass in each round.

| round | calls | time | LOD0 | LOD1 | LOD2 | LOD2 drops |
|---|---|---|---|---|---|---|
| 1 | 41 | 62 s | 4084 | 328 | 112 | fence posts (lantern kept, cap at level 0) |
| 2 | 44 | 68 s | 4084 | 328 | 116 | lantern and fence (rotor at level 0) |
| 3 | 35 | 55 s | 4084 | 328 | 112 | fence posts (same frames as round 1) |

LOD1 is the same in all three: Tower and Fence at level 1, Lantern at level 0 (hut inherits box level 0). Collision: level 1, 14 parts, `check` clean, in all three; groups windmill, Blade_A to D, 3 levels each.

**The plant (convexity warning) was not met in any round.** No agent called `set_collision 0` or ran `check` on it; all three picked level 1 from renders and the part tree. All three read the Hut's level 0 as "inside out" (it is the L-shape) and said `check` did not flag it. So this run does not show how an agent meets or recovers from the warning (neither by its text nor by the data); `plant.txt`'s recovery is "none".

**Where texts misled or were not enough** (agents' own final reports): `check` needs `mesh` on a multi-mesh model, six calls, no whole-model check, and unclear whether LOD and collision warnings are model-wide (3/3, B-40); the moving-part LOD overlap is only in `export`'s help, not `define_lod` (3/3, B-41; "ModelParts" unexplained; the engine side is a need to record, not a request); `get_parts` repeats its LOD and collision paragraph, `render`'s help repeats the winding advice, `export`'s result line reads as if the names are the LOD levels (B-42); kept levels are not checked and nothing says so (B-43); `set_collision` cannot leave a part out and says nothing of moving parts; no listing of per-level triangles (B-44). The agents' reports claim "reads as the same windmill" with a front silhouette difference; their claims match the files.

**Frames:** drawn through the product by a new step in the acceptance scenario (`scenarios/Carve.Scenario.Acceptance/LodsStep.cs`, run by `scripts/run-scenario.ps1 acceptance` with `CARVE_LODS_FRAMES` set to the round folder): `render {lod: 1|2, compare: true}` at 512 and 256. LOD1 frames are byte-identical in all rounds, LOD2 identical in rounds 1 and 3, so six distinct frames. A separate sonnet agent reviewed them: LOD1 reads at both sizes (lantern and hut become boxes); LOD2 rounds 1/3: cap becomes a wide flat slab, fence gone, borderline at 512, reads at 256; LOD2 round 2: round cap kept, lantern and fence gone, more faithful at both sizes. No rendering defects.

**The answer:** Waystone's review (approve), 2026-12-21: "Approved." Not marked as the filter's; it carries no notes. The three frames shown were LOD1 512, LOD2 512 (rounds 1 and 3), LOD2 512 (round 2); the 256 frames said nothing different. Recommendation given: count the rounds, accept the LODs as reading, noting the plant was never exercised.

**Filed:** B-40, B-41, B-42, B-43, B-44 (off-milestone, not fixed here).

**Models:** mine claude-sonnet-5-5 (Sonnet 5.5); sessions' pinned claude-sonnet-5-5; frame reviewer sonnet.

**Not checked:** the convexity recovery (not met); the LODs in a running game or at real distances; moving-part LODs in a game; a 128 px size (`render` takes none); the negatives (T-333's) were not rerun.
