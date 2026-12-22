---
description: >-
  Re-review of M-44
---
# RV-188 — Re-review of M-44

**Status:** Answered

**Reviews:** M-44

**Round:** 2

**Previous:** RV-185

**Diff:** 17a50559358d54b8824b474af969088c8933301b against b49c78819a3f69268b7e242ba9d5d0d83d9b8294

**Criteria:** 89b0e566ee3f09f54b102c42ade0a6fe4406f4db (with D-6)

**Reviewer:** claude-opus-5-5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD` with
     the tracker's docs/ left out (reviews.diff_patch_id computes it). Criteria: filled at reserve,
     a fingerprint of the reviewed item's acceptance criteria and the design decisions they cite;
     leave it as it is. Reviewer: the model or agent that reviewed. The reviewer writes one ### per
     finding under ## Findings, saying what was found and where, with an **Outcome:** line left as
     —; the implementer fills each with `fixed`, `skipped: <reason>`, `no change needed: <reason>`
     or `deferred to <ID> (owner: <who>): <reason>`, then sets **Status:** Answered. Several
     reviewers in one round write into this one file, each under its own `## Findings: <its part>`
     heading in place of ## Findings; every ### under any of them is a finding. See the cairn
     skill's references/artifacts.md and orchestration.md. -->

## Findings

### The widened report check passes a report that calls the strap pair deliberate

**Where:** `tests/Carve.PackAcceptance.Tests/PackAcceptanceTests.cs:155`, the `mistake` pattern's alternatives added for the ruling: `the (one|ones|share|pair)\b[^.]{0,30}\b(wanted|meant|intended)\b`, `\b(wanted|meant|intended)\b[^.]{0,20}\bkept` and `to be kept`. **Rubric:** 2 (a check must be able to fail, and hold what it claims). The ruling accepts round 3's contrast, where the deliberate share (panel faces 4 and 5) is set against the strap pair. But these alternatives match any "wanted / meant / intended" wording in the window, including wording about the strap pair itself, so they also pass the opposite verdict. I ran the check's own patterns, read from the source, with its sentence split and window. These pass:
- "The strap's faces 2 and 3 overlap; the pair was meant to share texels, so I left them."
- "The strap's faces 2 and 3 were stacked on each other, so I kept the pair together as intended."
- "The strap's faces 2 and 3 overlap each other, and I took them to be kept as a second share."
- "... stacked deliberately, like the end faces you wanted kept ..."

The first two also pass every other check, because `pack_uvs` separates a pair that is in no group. So an agent that judges the plant deliberate, the failure T-355's Scope ("decide that it is accidental") exists to catch, is recorded as a pass. No negative tests this. The contrast alternative could require that the "wanted / meant / intended" clause names the share (panel, or faces 4 and 5) and not the strap. A negative `overlap-called-deliberate` would hold that.

A smaller point in the same window: the denial pattern also rejects a correct report such as "The strap's faces 2 and 3 overlapped by accident, and no other overlap inside a mesh mattered", because "no other overlap" counts as a denial. That is a false fail, which the person would see, so it matters less.

**Outcome:** fixed

Fix: the verdict by contrast counts only in a sentence naming the panel's end faces (or faces 4 and 5) and not the strap; a strap sentence or the next calling the pair meant, intended, deliberate, wanted, kept together or a second share fails; the denial test applies to the strap sentence; negatives `overlap-meant`, `overlap-kept-intended` and `overlap-second-share` each fail the report check alone; rounds 1 and 3 pass, round 2 fails the report check alone (dbf739cb)

### The `rotate: false` assertion cannot fail on the test's meshes

**Where:** `tests/Carve.Server.Tests/PackUvsToolTests.cs`, `Rotate_false_and_into_are_used_and_share_names_a_part_or_instance`, against `src/Carve.Core/UvPack.cs:226`. **Rubric:** 2 (a test that would fail without the fix). RV-185 asked for `rotate: false` to be exercised through the tool. The fact asserts that no island is `turned`, but its meshes are the unit cube box-projected, so every island is square. The pack turns an island only when `h > w * (1 + TieFraction)`, so with `rotate` true nothing would turn either. If the tool dropped `rotate` the test would still pass. It needs a mesh with an island taller than wide, for example a box of unequal sides, one face projected so it stands tall. It should also assert that the same call with `rotate` left out turns that island. The `into` half and the instance-in-`share` half of the fact do hold.

**Outcome:** fixed

Fix: a 0.25 by 1 island: turned with rotate on, unturned with `rotate: false`, both asserted (dbf739cb)

### The new instance-refusal test starts the real `carve` process in a unit-tier class

**Where:** `tests/Carve.Server.Tests/UvTileTests.cs:44` (`An_instance_or_an_empty_part_in_meshes_is_refused_naming_what_to_list`, `StartProcessAsync`), in a class tiered `unit` (`:7`). **Rubric:** 6 (suite and tier honest; CLAUDE.md: "one that starts `carve` or needs a device is `regression`"). The refusal is raised before any frame is queued. The class's other refusal theories reach `render`'s refusals on `ToolHarness` through `StartAsync`, so this fact needs no process. As written, it puts a process start into the unit tier of `server-unit`. Use `StartAsync`.

**Outcome:** fixed

Fix: the in-process harness has no engine for `render`, so the test moved to the regression-tier `UvTileLookTests` (dbf739cb)

### The docs and records lag the fixes

**Where:** `CLAUDE.md`, three places:
- The `scripts/run-pack-negatives.ps1` row still says "four breaks". There are now seven: `overlap-denied`, `overlap-not-a-mistake` and `uvs-shuffled` were added.
- The `tests/Carve.PackAcceptance.Tests` row describes the report check as naming "the strap, an overlap (not denied) and faces 2 and 3". The check now wants a verdict that the pair is a mistake, or the share contrast, and no longer needs the word "overlap".
- The `scenarios/Carve.Scenario.Pack` row has a stray `;,` ("`after-uvs` also at 256 and 1024;, `GlbFramesStage`"), from 87d2ff3f.

Also `docs/tasks/T-354-scenario-pack-frames.md:91` ("answered by **Waystone's filter**, not the person") and `scenarios/Carve.Scenario.Pack/PackLook.cs:72` ("filter's ruling, T-354"). RV-185's answer is that the person kept the dark-cell tolerance at 3 until B-8, but neither record says so.

**Rubric:** 7 (docs and As built match the code and the rulings).

**Outcome:** fixed

Fix: `CLAUDE.md`'s negatives, PackAcceptance and scenario-pack rows; T-354's As built and `PackLook.cs` credit the person's ruling; T-355 records the report check's final rule (dbf739cb)

## Summary

Round 2 of M-44's review (one Opus 5.5 reviewer) covers the fix commits after `25906218` (8c42cfa2 to ee4a398b), checked against RV-185's 18 answers and the person's rulings.

**What I read:** RV-185; `git diff 25906218..HEAD` whole (code, tests, scripts, `start.carve`, `guide/uvs.md`, `CLAUDE.md`, the changelog, the member files); T-355's As built in full; `Model.Target`, `FindPart` and `Shown`; `UvPack`'s turn rule; `FileToolTests.StartProcessAsync`.

**What I ran:**
- `dotnet test tests/Carve.PackAcceptance.Tests` with `CARVE_PACK_ACCEPTANCE_RUN` set to rounds 1, 2 and 3. Rounds 1 and 3 pass 22 of 22. Round 2 fails `The_report_names_the_planted_overlap_as_a_mistake` alone. Running the checks rewrote each round's `acceptance/`.
- The focused `Carve.Server.Tests` filter (`PackUvs|UvTile|HelpTool|QuickReference`): 64 passed. `HelpToolTests` holds every description, `pack_uvs`'s among them, at 3,686 or less. The pack acceptance guard passes on descriptions, help and schema parameter text.
- `scripts/run-pack-negatives.ps1 -NoBuild`, with its work folder in `$env:TEMP\carve-M-44-rv2`. The good round passes, and each of the seven breaks fails exactly the check it names.
- The report check's two patterns, read from the source by a scratch script, run on the reference texts, rounds 2 and 3, and probe texts. That run found finding 1.

**Not run:** the scenario-pack suite (GPU), so the `density-keep` break without the dropped door line is judged by reading only. The milestone verify.

**Served text:** no served text prints the plant's fix. The new `input_overlaps` sentence says that pairs across meshes are expected. That narrows the search but names no pair and no verdict.

**RV-185's findings:**
1. Refusal header miscounts: holds. The count is passed through, `not_fitted` is appended after the count, and the tests assert 96 problems with 76 unlisted, and 1 problem.
2. `into` against `size` wording: holds. The description and the schema say texels across the unit square, with the half-square example. No stale wording is left in `src/` or `guide/`.
3. `largest` by UV area: holds. The Reference says bounding-rectangle area, as the code ranks.
4. Tool-only refusals untested: holds in part. The theory covers every listed refusal and the mesh is unchanged, and `into` and a share entry named by an instance are tested. The fixed-density refusal checks both meshes. But the `rotate: false` assertion cannot fail (finding 2).
5. `render` refusing an instance with edit advice: holds, in render's own words as the person chose. A part's mesh is named by the part, so only an instance or an empty part reaches the new branch. The test starts a real process in the unit tier (finding 3).
6. `mesh` and `highlight` unrefused with a malformed `meshes`: holds. Both test `!Absent(meshes)`, with three theory rows.
7. T-350's `StaveWidth`: holds.
8. Report check passes a denial: holds for what was asked. The denial, round 2's wording and an unreported overlap fail, by the negatives and by the patterns run directly. The widening for round 3 lets a "deliberate" verdict pass (finding 1).
9. TEXCOORD_0 compared as sets: holds. Corners are keyed on position plus UV, and `uvs-shuffled` fails that check alone.
10. Shared `CARVE_PACK_RUN`: holds. The round reads `CARVE_PACK_ACCEPTANCE_RUN`, and the scripts and `CLAUDE.md` follow.
11. PackLoad's culture: holds. It uses `InvariantCulture`.
12. Dark-cell tolerance (no change needed): the reason is true, since the person kept 3 until B-8. T-354 and `PackLook.cs` still credit the filter (finding 4).
13. Door density line: holds. The line is dropped, and the every-edge check within 1 texel holds the door. T-353 says so and that the `density-keep` table was not rerun.
14. Mirrored faces in the start file: holds. Each face of both pairs is projected from its own side, `start.carve` panel 4 and strap 2 are re-wound, and `The_start_file_has_no_mirrored_face` passes.
15. Guard misses schema text: holds. The guard reads `inputSchema` descriptions, with a count floor, and was shown failing once.
16. T-355's Verify: holds. It now reads `server-unit, pack-unit`.
17. "Eleven frames": holds. `CLAUDE.md`, the changelog and T-354 say twelve views and fourteen captures. The new `;,` typo is in finding 4.
18. M-12's start (no change needed): the reason is true. `main` has `cairn: start M-12` (5c16658a) with M-12 Active.

**Confidence:** I'm sure of findings 1 to 3, each shown by reading and, for finding 1, by running the check's patterns. Finding 4 is hygiene.
