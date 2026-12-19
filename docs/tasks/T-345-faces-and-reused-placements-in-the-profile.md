---
description: >-
  The profile counts faces by line, fn and part, and flags each place's built, instance and kept placements, its totals equal to the budget's
---
# T-345 — Faces and reused placements in the profile

**Status:** Open

**Pri:** P1

**Milestone:** M-46

**Batch:** — (standalone)

**Depends on:** T-344

**Verify:** server-unit, model-script-unit, parts-functions-unit

**Perf:** skip: Carve declares no heavy suites

## Goal

The profile says where faces were made, and which placements were reused. Each place line shows how many of its
placements were built, were instances of a key built earlier, or were kept from the record on a rerun. The profile's
face total equals what the face budget counted.

## Scope

- **Faces**: `RunScriptTool`'s host measures `CountedFaces()` after every tool call and every place (it already does
  so for the budget after a call) and charges the signed change since the last measurement through T-342's hook.
  This charges:
  - a part body's faces to the body's lines while it builds;
  - a kept key's faces to its place line;
  - nothing for an instance;
  - a negative figure for a delete.

  Test the sum of every line's `self` faces against `faces.used`.
- **Placement flags** in `ScriptPlacements.Place`/`Commit`: each placement is exactly one of these:
  - `built`: its key's body ran for it;
  - `instance`: an `instance_of`, or a later placement of a key already built or kept this run;
  - `kept`: the first placement of a key kept from the record (T-291).

  An empty part counts under the same rule. A place line shows `built`, `instances` and `kept` (summing to its
  `runs`), and each part in `functions` shows the same three.
- **Kept counting**, the person's ruling at planning (2026-12-18):
  - A kept placement shows 0 steps, and the faces the face budget counts for it, on its place line, flagged kept.
  - An instance shows 0 steps and 0 faces, flagged as an instance.
  - The profile's totals always equal the budget's counters.

  The face budget rule is unchanged (D-8). Add a sentence to T-342's D-8 *Profile* paragraph.
- **Content**:
  - `help {"tool":"run_script"}` and `guide/parts.md` show a rerun's profile on a small part script (the help's
    existing part example, or `samples/stone-room.carvescript`), with `kept` and `instances`.
  - `guide/scripts.md` says how a kept placement is counted.
- **Tests** (unit, `ToolHarness`):
  - a part placed three times: built 1, instances 2, faces once;
  - the same script rerun unchanged: kept 1, instances 2, 0 steps in the body, faces equal to the budget's count;
  - one argument changed on the rerun: built 1 for the changed key;
  - `samples/stone-room.carvescript` run then rerun: the totals equal `CountedFaces` and the run's steps, and every
    kept placement T-293 named is flagged kept;
  - the face-limit error: per-line faces name the lines that made them;
  - a `delete` line's negative faces.

## Notes

- This task depends on T-344's shape. It fills fields, and adds none but `built`, `instances` and `kept`.
- A part whose body places children always reruns its body (T-291, Waystone's filter's answer, recorded in M-36's
  retrospective). Its children's own place lines carry their flags. Write what a rerun of the room shows in
  `### As built`.
- `parts-functions-unit` is on `**Verify:**` because the parts acceptance checks read `run_script`'s answer through
  a linked harness.
