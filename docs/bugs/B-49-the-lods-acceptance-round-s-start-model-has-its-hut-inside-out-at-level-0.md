---
description: >-
  The windmill's Hut blockout (level 0) in the LODs acceptance start model is wound inward, so agents saw it and never met the convexity plant; turn it outward and run the acceptance rounds again
---
# B-49 — The LODs acceptance round's start model has its Hut inside out at level 0

**Status:** In Progress

**Severity:** Major

**Milestone:** M-12

**Depends on:** T-334

**Verify:** server-unit, lods-unit

## Symptom

In T-334's three rounds no agent met the convexity plant: each saw in a render that the Hut's level 0 was inside out
and chose collision level 1 straight away, so how an agent recovers from `check`'s convexity warning was never seen.

## Cause

`scripts/lods-round/start.carve`, made by `ReferenceRound.Make_the_start_file` (T-333): the Hut's level 0 has a
signed volume of -4.5 (every other mesh and level is positive, the Hut's level 1 6.0), so its faces are wound inward.
Nothing checks a kept level's winding (B-43). An inward mesh may also read as not convex to T-328's test whatever its
shape, so the plant may have been met for the wrong reason in T-333's reference round.

## Fix

The person's ruling (2026-12-21): fix the Hut and run the rounds again.

- Wind the Hut's level 0 outward in `ReferenceRound.Make_the_start_file`, its L-shape unchanged, and remake
  `start.carve`. Nothing else in the start model, the brief or the budgets changes.
- Show the plant still holds on the fixed model: `check` after `set_collision 0` warns of the Hut as not convex, and
  of nothing else; level 1 gives no warning. Hold every mesh and level of the start model outward (signed volume > 0)
  in a test, so it cannot recur. Re-run T-333's negatives.
- Run three new rounds as T-334 did (T-334's `### As built` has the commands), change nothing between them, run
  T-333's checks, have the frames reviewed, and ask the person whether they count, as T-334 did. T-334's rounds are
  kept, not replaced.
- File what misled the agents off-milestone, unless B-40 to B-44 already cover it.

## Verified by

Claude Sonnet 5.5 (claude-sonnet-5-5), 2026-12-21. Fix: `ReferenceRound.BuildStartAsync` winds the Hut's level 0 outward (every face loop reversed, L-shape unchanged); `scripts/lods-round/start.carve` remade. New test `Every_mesh_and_level_of_the_start_file_is_wound_outward` (signed volume above 0 for every non-instance mesh and kept level; it fails on the old file with "Hut level 0: signed volume -4.5"). The plant still holds (existing tests): `set_collision 0` then `check` warns of the Hut only, level 1 no warning, the by-numbers table unchanged. `run-lods-negatives.ps1`: the good round passes and all seven breaks are caught by exactly their checks.

Rounds 4 to 6 (new sessions, claude-sonnet-5-5 pinned, side by side, nothing changed between them, none re-run; T-334's rounds kept). T-333's checks pass in each (24 of 24 with the new test).

| round | calls | time | LOD0 | LOD1 | LOD2 | convexity |
|---|---|---|---|---|---|---|
| 4 | 36 | 46 s | 4084 | 328 | 104 (all level 0, fence dropped) | `check` warning met (call 17) after get_parts showed Hut convex:false; set_collision 1 at once |
| 5 | 41 | 58 s | 4084 | 280 | 112 (level 1; cap, lantern, blades level 0; fence dropped) | warning not met: found by get_parts' convex flag, Hut renders and meshes; level 1 |
| 6 | 35 | 52 s | 4084 | 328 | 112 (same as 5) | `check Hut` warning met (call 12), then Hut meshes; level 1 |

Collision level 1, 14 parts, check clean, in all three. Nobody quoted the warning's text "keep a simpler level" (level 1 is finer), and nobody tried to mend the Hut. Misleading or missing: see B-40, B-41, B-43 (each extended with what was seen again); no new item needed.

Frames (`scripts/run-scenario.ps1 acceptance`, `CARVE_LODS_FRAMES`, 512 and 256): LOD1 identical in rounds 4 and 6; LOD2 identical in rounds 5 and 6. A separate sonnet agent: LOD1 reads at both sizes (cube lantern, box hut); LOD2 round 4 reads only loosely (blocky tower with a merged L hut, rotor lost); LOD2 rounds 5 and 6 read well at both sizes. No rendering defects.

Answer: Waystone's review (approve), 2026-12-21, "Approved.", no notes, not marked as the filter's. Four 512 frames shown (LOD1 r4+r6, LOD1 r5, LOD2 r4, LOD2 r5+r6); the 256 frames said nothing different. Recommendation: count them, LOD2 of round 4 the weakest.

Models: mine claude-sonnet-5-5; sessions claude-sonnet-5-5; frame reviewer sonnet. Filed: none new (B-40, B-41, B-43 extended). Copies: `G:\My Drive\artifacts\carve\M-12\B-49\round-4` to `round-6` (and negatives.txt).

Not checked: the LODs in a running game; a 128 px size; no check fails an LOD that reads badly; the reviewer's frames were the whole panels, not crops.
