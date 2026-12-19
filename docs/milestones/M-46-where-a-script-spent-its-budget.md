---
description: >-
  Optional profiling of a script run: steps, faces and calls by function, part and line, on success and on a limit error
---
# M-46 — Where a script spent its budget

**Status:** Planned

**Depends on:** M-35, M-36

**One-liner:** *Optional profiling of a script run: steps, faces and calls by function, part and line, on success and on a limit error*

## What this milestone delivers

When a run hits the step or face budget, the error names the line where it stopped, not where the work was done. A
profile shows where it went.

- Optional profiling: steps, faces made and call counts by function, part and source line, with work done directly
  kept apart from work in nested calls.
- The most expensive places and the budget totals are returned on success and with a limit error. Reused part
  placements are flagged.
- The budgets stay fixed ([D-8](../design/D-8-scripts-the-call-journal-and-atomic-edits.md), *Budgets*).

Content: a script with a deliberately expensive loop followed by a cheap statement that crosses the limit. The report
names the loop and the failing line, and the model is rolled back.

## Why

From the VT-82 terminal build's feature request, filed as
[carve#4](https://github.com/Arcodiant/carve/issues/4) (2026-12-18). The build hit the step limit while making a
cable. Moving a lookup table out of a lettering loop earlier in the script freed enough steps, but nothing in the
error pointed there.

## Open at planning

- Whether profiling is an argument to `run_script` or always on, and what it costs.
- How much of the profile is returned at each verbosity.
- How a kept (not rebuilt) placement is counted on a rerun.

**Decided at planning (2026-12-18).** The person decided the four open questions; each took the planner's
recommendation.

- **Switch** (the person): the counts are always kept. A `profile: true` argument on `run_script` adds the profile
  to a successful result. A step or face limit error always carries it, whether asked for or not.
  - The planner's choice, for the person to confirm: with `profile: true`, any other error that stops a run (not a
    read error) carries it too.
  - The cost: the interpreter ran 934,414 steps in about 130 ms on this machine at planning (Release). T-342 measures
    the counts against that and reports past 10 %. There is no timing test.
- **Shape and verbosity** (the person): as sketched below.
  - `silent` gives the totals only.
  - `summary` gives the totals; the top 5 lines by steps, merged with the top 5 by faces; every fn and part called;
    and the nested scripts.
  - `full` gives every line that took a step or made a face.
  - On a limit error the profile follows the error text on a `profile:` line, with `stopped`.
- **Kept placements** (the person): a kept placement shows 0 steps, and the faces the face budget counts for it, on
  its place line, flagged kept. An instance shows 0 steps and 0 faces, flagged as an instance. The profile's totals
  always equal the budget's counters, and D-8's budgets do not change.
- **Acceptance** (the person): one fresh-agent round on Sonnet 5.5 (T-347, T-348). It is given an over-budget
  script, a lookup table rebuilt inside a loop as in the VT-82 cable, and told only to make it run without changing
  the model. That shape and any fix for it are kept out of the help, the guide and the sample (M-36's lesson).
- **Found at planning:** `run_script`'s description is 3,685 characters, one under the 3,686 cap. T-343 moves its
  reference text to `help {"tool":"run_script"}` first.
- **Content:** `samples/over-budget.carvescript` (T-344) is the milestone's script. A computation-only loop stays
  under the budget, and a cheap statement after it crosses the limit. Its report names the loop and the failing line,
  and the model is rolled back. The help's worked examples (T-344, T-345) show it and a part rerun. There is no
  sound, motion or frame, so no listening or real-time pass is planned. Reachable through `run_script` from any MCP
  client.

The agreed sketch, at `summary`, on a step limit error:

```
line 20: the script passed its budget of 1,000,000 steps;
 nothing of cable.carvescript was kept, the model is as
 before the call
profile: {
 "steps": {"used": 1000001, "budget": 1000000},
 "faces": {"used": 96, "budget": 250000},
 "lines": [   // top 5 by steps + top 5 by faces
  {"at":"cable.carvescript:9", "runs":1,
   "steps":981240, "self":41, "faces":0},     // the for
  {"at":"cable.carvescript:3", "runs":40,
   "steps":980000, "self":980000, "faces":0}, // the table
  {"at":"cable.carvescript:14", "runs":12,
   "steps":310, "self":12, "faces":96,
   "built":1, "instances":11, "kept":0},    // a place
  ...],
 "functions": [
  {"fn":"glyph_width", "calls":40,
   "steps":980400, "self":980400, "faces":0},
  {"part":"bracket", "calls":12, "built":1,
   "instances":11, "kept":0,
   "steps":290, "self":290, "faces":96}],
 "scripts": [  // nested run_script, when any
  {"script":"inner.carvescript", "runs":1,
   "steps":5100, "faces":0}],
 "stopped": "cable.carvescript:20"
}

steps = all work while it ran (nested calls too)
self  = work done directly on that line or in that fn
```

The order the tasks run in:

| Wave | Tasks | Why |
|---|---|---|
| 1 | T-342 (Core counts), T-343 (description room) | Side by side: one is in the Core, the other in `RunScriptTool.Text` and `HelpTool` |
| 2 | T-344 (steps reported, limit errors, sample) | Builds on both. It decides the error format and the script naming the rest read |
| 3 | T-345 (faces, built/instance/kept) | It changes the same server files as T-344 |
| 4 | T-346 (scenario-stairs stage), T-347 (round and checks) | Side by side: a scenario file and a new test project |
| 5 | T-348 (the acceptance run) | Once the round is settled and the scenario holds |

T-342 and T-344 decide formats that the others build on, so plan them on the stronger model.

## Required tasks

- [ ] [T-342](../tasks/T-342-the-script-profile-counted-in-the-core.md) — Carve.Core counts a script run's steps by line, fn and part, each total and direct, with a host hook for faces and placement flags
- [ ] [T-343](../tasks/T-343-run-script-s-description-makes-room.md) — run_script's reference text moves to help {"tool":"run_script"}, leaving its description room under Claude Code's cut
- [ ] [T-344](../tasks/T-344-run-script-returns-where-the-steps-went.md) — run_script's profile: true returns steps by line, fn and nested script, and a step or face limit error always carries the profile
- [ ] [T-345](../tasks/T-345-faces-and-reused-placements-in-the-profile.md) — The profile counts faces by line, fn and part, and flags each place's built, instance and kept placements, its totals equal to the budget's
- [ ] [T-346](../tasks/T-346-scenario-stairs-the-profile-through-the-real-server.md) — scenario-stairs gains a profile stage: the expensive-loop sample at the step limit and a part rerun's kept placements, through the real carve
- [ ] [T-347](../tasks/T-347-budget-profile-acceptance-checks-and-round.md) — The round folder, brief, checks and negatives for M-46's over-budget script acceptance run, shown catching every planted break
- [ ] [T-348](../tasks/T-348-budget-profile-acceptance-run.md) — A fresh agent brings an over-budget script under the step budget from the limit error's profile alone, with the model unchanged

## Retrospective
