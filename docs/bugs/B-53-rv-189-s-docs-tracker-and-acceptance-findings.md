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

Claude Sonnet 5.5 (claude-sonnet-5-5), 2026-12-21. No frames, no game run, no src/ or Core/Server test edits (B-52's).

Per RV-189 finding:
- guide/parts.md says two things about export's LOD chain: guide/parts.md:12 is cut to one sentence pointing to `#lods-and-collision`, where the current text is (and the over-8-levels warning). Held by nothing automatic (prose); read against line 55. Also (coordinator's addition, B-52's wording): guide/parts.md:54 and guide/tools.md's `check` row now say a collision part can warn as not convex and as wound inward (inside out); described in words, not quoted, because B-52 (commit 3935b910 on bug/B-52) had not landed on this branch. guide/tools.md's `get_parts` row says only "convexity", left as it was.
- guide/scripts.md lacks the new refused tools: the **Refused** list now names `define_lod`, `delete_lod`, `set_collision`, `relate`, `unrelate`. Prose, not held by a test.
- T-332's Verify: adds scenario-export, scenario-materials, scenario-parts, with a dated note; T-333's: adds lods-unit, with a dated note. Held by `cairn lint`/verify reading the Verify lines.
- The acceptance checks do not check brief item 3: new fact `Check_has_no_warning_beyond_the_collision_and_budget_ones` (check on the saved model; a warning that is not `collision...` and not "against a budget of" fails). New recorded (not failed) `Decimating_is_recorded` writes `decimate	N calls` to numbers.tsv. Held by the lods-unit suite and by the new negative `other-warning` (a face deleted from the Tower before the LODs: check warns "4 edges belong to only one face"), caught by that check alone. `run-lods-negatives.ps1`: good passes, all eight breaks caught by exactly their checks, the seven earlier ones unchanged.
- CLAUDE.md's Layout: the Acceptance row names `LodsStep.cs` and `CARVE_LODS_FRAMES`; the LodsAcceptance row names `lods-unit`, its `server-unit` closure, B-49's winding test, the new check and the decimate record, and says eight breaks. Prose.
- guide/tools.md: `render_glb`'s and `export`'s *More* link `parts.md#lods-and-collision`. Prose.

Rounds under the new check (copies in scratch; the kept originals untouched; each now 26 of 26 facts): B-49 round-4, round-5, round-6 all pass, `check` warnings empty, decimate 0 calls. T-334 round-1 and round-3 pass, same. T-334 round-2: the new check passes (warnings empty, decimate 0 calls), and the other 25 pass; `Every_file_tool_path_is_under_the_session_folder` fails on the copy only because that round's tool calls use absolute paths of its original folder (`C:\Users\andre\AppData\Local\Temp\carve-T-334\round-2`), which a copy elsewhere is not under; I did not re-run it at that path as a folder already exists there that I did not make. No round that passed now fails; nothing to report to the person.

Judgement call, not the spec's wording: "no warning at all" would also fail the `lod-over-budget` break (an LOD over budget is a `check` warning), changing a break the spec says must not change. So the new check leaves out collision warnings and over-budget warnings, which their own checks own; any other warning (stale cut, open edge, envelope, relationship, missing part) fails. If the person wants a strict no-warning check, the budget and collision checks would each also fail on their breaks.

Not checked: the new check against B-52's reworded convexity text (it relies on the `collision` prefix and the phrase "against a budget of"); a real fresh-agent round (none run); `cairn bug B-53 verify`'s run on the siblings' merged state.
