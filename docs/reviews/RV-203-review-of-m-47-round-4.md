---
description: >-
  Review of M-47, round 4
---
# RV-203 — Review of M-47, round 4

**Status:** Answered

**Reviews:** M-47

**Round:** 4

**Previous:** RV-202

**Diff:** 5e09531984d51247ecac0f78281d85afb5c7bb9c against origin/main

**Reviewer:** claude-opus-5-5 (one reviewer: the answers to RV-202 and d241da42)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

Read-only review of RV-202's answers and `d241da42`. The filtered tests pass: Patina.Server tools (21), Carve.Server
help and graph-slot (28), and TextNode (39). No sample changed.

### CLAUDE.md's Labels row still lists the luma-spread check that was dropped

- **Where:** `CLAUDE.md:112`, the `scenarios/Carve.Scenario.Labels` row ("..., a luma spread of at least 25").
- **Rubric:** stale agent-facing docs (RV-202 finding 3's answer).
- **What is wrong:** the check was dropped in RV-198, and `LabelsWorld` says so, but the Layout row still lists it.
- **Severity:** nit

**Outcome:** fixed

*Answer:* the row now says there is no separate luma spread, which the ink and glow margins imply.

### T-390's As built still says layer graph channels give no notes

- **Where:** `docs/tasks/T-390-graph-slot-parameters-in-carve.md:115` and `:124`, and the new line at `:108`.
- **Rubric:** tracker hygiene.
- **What is wrong:** the As built still says layer channels give no notes, which RV-194 changed. The new line also lacks
  a full stop.
- **Severity:** nit

**Outcome:** fixed

*Answer:* the loose line is replaced by a closing bullet, "Since the review". It says `check` has a `notes` list with
`ok` true, that layer channels and breakups give notes, gives the `materials['<name>'].` prefix and the
`(at codepoint N of the text)` wording, and says limits are worded in UTF-16 code units. The original record is kept
above it.

### T-397's CFF bullet has a stray comma

- **Where:** `docs/tasks/T-397-validate-untrusted-fonts-before-stb-reads-them.md:28`.
- **Rubric:** wording.
- **Severity:** nit

**Outcome:** fixed

*Answer:* the comma is removed.

Checked, no finding:

- the note wording everywhere an agent reads it;
- the description cap;
- `guide/materials.md`'s three note forms against the tests;
- T-390's added line;
- T-397's CFF bullet;
- `LabelsWorld.Frame`'s summary;
- samples unchanged.

## Summary

Round 4: one Opus 5.5 reviewer checked RV-202's answers and `d241da42`. All three hold. Three new docs nits were found and fixed in docs only: a `CLAUDE.md` row and two task files.
