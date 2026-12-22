---
description: >-
  Review of M-47, round 6
---
# RV-209 — Review of M-47, round 6

**Status:** Answered

**Reviews:** M-47

**Round:** 6

**Previous:** RV-204

**Diff:** 506f7743371ea6d2ed0f7d64903a2146ae9f3eb2 against origin/main

**Reviewer:** claude-opus-5-5 (one reviewer: the rebase onto main after M-44 and the renumber to version 17)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

Read-only review of the rebase onto `main` after M-44 (`e55f6a1a`) and of the renumber to version 17. The filtered
file tests pass (194): `SlotParametersFileTests`, `CarveFileTests`, `LodFileTests`, `MaterialLayerTests` and
`GeneratedFileTests`.

### The unreleased changelog still says slot parameters are "Carve file version 16"

- **Where:** `docs/changelog/UNRELEASED.md:7`. Its source is T-390's summary (`docs/tasks/T-390-*.md:3`) and the
  milestone's task line (`M-47-text-as-a-mask.md:164`). Milestone lines :177 and :186 say the same.
- **What is wrong:** a file with slot parameters is version 17. Version 16 is M-44's LOD file, and it refuses
  `parameters`.
- **Severity:** should fix (the changelog and T-390's summary); nit (milestone :177 and :186).

**Outcome:** fixed

*Answer:* the changelog, T-390's summary, the milestone's task line and lines :177 and :186 now say version 17. :177
also notes that it was 16 at planning. The plan's own lines (T-390's Scope, the milestone's planning notes) keep their
history, and the As built and retrospective record the renumber (`aa04d798`).

### Three test names and one load-test name still say version 16

- **Where:** `tests/Carve.Server.Tests/GraphSlotParametersToolTests.cs:34`, `:190` and `:206`;
  `tests/Carve.LabelsLoad.Tests/LabelsLoadTests.cs:82`.
- **What is wrong:** each body asserts `"carve": 17`, but its name says 16.
- **Severity:** nit

**Outcome:** fixed

*Answer:* all four are renamed to say 17, and nothing else references the old names (`7d74ce77`).

### The relate texts list the versions a related model can have, but leave out 17

- **Where:** `src/Carve.Server/RelateTool.cs:14` (the description) and `:34` (the Reference),
  `src/Carve.Server/HelpTool.cs:43`, and the parenthetical in `src/Carve.Server/SaveTool.cs:97`.
- **What is wrong:** a related model with graph slot parameters is version 17, which the lists leave out.
- **Severity:** nit

**Outcome:** fixed

*Answer:* each list now ends "17 with a graph slot's parameters". `relate`'s description measures 1,971 of 3,686. M-44's
LOD text is unchanged (`7d74ce77`).

Checked, no finding:

- **The writer's lowest version** in every combination of LODs, collision, slot, layer and breakup parameters.
- **The reader at 17:** `GraphSlotKeysV17` from 17, top-level keys taken through 16, and `HoldsParts` and
  `ReadableVersions` at 17.
- **M-44's version 16 files** read unchanged.
- **A version 16 or 15 file with `parameters`** is refused.
- **The conflict resolutions** in `CLAUDE.md`, `tests.json`, `GeneratedFileTests.cs` and `guide/tools.md` keep both
  sides.
- **`labels.carve`** changed its version line only, and only M-47's samples are in the diff.
- **No stale "16 for parameters"** remains in code, guide or `CLAUDE.md`.

## Summary

Round 6: one Opus 5.5 reviewer checked the rebase onto `main` after M-44 and the renumber to version 17. The design and the conflict resolutions hold. Three places still said 16 for parameters, and all are fixed.
