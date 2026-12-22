---
description: >-
  Fix RV-189's docs, tracker and acceptance findings on M-12: the guide's stale render_glb paragraph, scripts and tools rows, CLAUDE.md's Layout, members' Verify lines, and an acceptance check for brief item 3 run again on the kept rounds
---
# B-53 — RV-189's docs, tracker and acceptance findings

**Status:** In Progress

**Severity:** Major

**Milestone:** M-12

**Verify:** lods-unit, server-unit

## Symptom

RV-189 (the review of M-12, round 1) found these in the milestone's docs, tracker and acceptance checks. Each finding's
text, with file and line, is in docs/reviews/RV-189-review-of-m-12.md.

- *guide/parts.md says two different things about export's LOD chain; one of them is out of date* (Major).
- *guide/scripts.md does not list the new tools a part-function body refuses*.
- *guide/tools.md's `render_glb` and `export` rows do not point to the LODs section*.
- *CLAUDE.md's Layout does not cover the acceptance scenario's new LODs frame step*.
- *T-332's Verify misses the suites that run the viewer it changed*; *T-333's Verify does not name the suite that runs
  its tests*.
- *The acceptance checks do not check brief item 3*.

## Cause

See each finding.

## Fix

- guide/parts.md:12: cut the stale export bullet to a pointer to *LODs and collision*, where the current text is.
- guide/scripts.md's **Refused** list: add `define_lod`, `delete_lod`, `set_collision`, and `relate`, `unrelate`,
  matching `help {"topic":"scripts"}`.
- guide/tools.md: `render_glb`'s and `export`'s *More* link `parts.md#lods-and-collision`.
- CLAUDE.md: the Acceptance row names `LodsStep.cs` and `CARVE_LODS_FRAMES`; the LodsAcceptance row names `lods-unit`,
  its `server-unit` closure and B-49's winding test.
- T-332's `**Verify:**` adds scenario-export, scenario-materials and scenario-parts; T-333's adds lods-unit, each with
  a dated note that the milestone's verify ran all suites.
- Acceptance: a check that `check`, on the saved model, gives no warning at all (brief item 3), and `numbers.tsv`
  records whether any decimating tool was called. Run T-333's checks again on the kept rounds 4 to 6
  (`G:\My Drive\artifacts\carve\M-12\B-49\round-4` to `round-6`) and 1 to 3; report each round's result as it is. If a
  round that passed now fails, stop and report: whether it still counts is the person's. Re-run the negatives: the new
  check is caught by a break of its own, and no other break changes.
- Not B-52's files (src/, the Core and Server tests): leave those.

## Verified by
