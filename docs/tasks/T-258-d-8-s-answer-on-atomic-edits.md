---
description: >-
  D-8 records what M-39 measured: how much of each edit is atoms and how much geometric decision, and whether a language over the atoms is worth building
---
# T-258 — D-8's answer on atomic edits

**Status:** In Progress

**Pri:** P1

**Milestone:** M-39

**Batch:** — (standalone)

**Depends on:** T-254, T-257

**Verify:** core-unit

## Goal

D-8's *Every edit is a sequence of atomic operations* and *Operations written by a consumer* are answered from M-39's measurements, so the next planning knows whether a language over the atoms is worth building.

## Scope

- **D-8** (`docs/design/D-8-scripts-the-call-journal-and-atomic-edits.md`):
  - under *Every edit is a sequence of atomic operations*: the atom set as built (T-251's signatures in one line each), and the table of every edit's lines before and after, atoms against geometric decision and refusal text (T-253, T-254 and T-255's tables, counted one way);
  - subdivide's time on the atoms;
  - what the atoms caught while the bevel was written (T-255);
  - whether the bevel was shorter and safer on them;
  - its certainty and *Enforced by* (T-252's goldens and T-254's guard test).
  
  Under *Operations written by a consumer*: a recommendation, built or not, with the reason drawn from those numbers. It stays **Open** for the person to settle: write the case, not the ruling. Under *GPU acceleration waits for a measurement*: one line saying the whole-array tier was not named (ruled at M-39's planning) and is still waiting on T-184.
- **D-5** (`docs/design/D-5-bevel-and-the-modifier-question.md`): *Destructive or modifier* moves from Open questions to a decision. A bevel is a destructive edit, Leaning (ruled at M-39's planning, 2026-11-28, by choosing a one-segment destructive bevel). Add a line that M-14 builds segments and profiles on M-39's bevel.
- **M-14** (`docs/milestones/M-14-bevel-and-finish.md`): a dated line under *What this milestone delivers* saying the one-segment bevel and its corner and layer rules landed in M-39, and that M-14 keeps segments, profile, smoothing by angle and its content (the crate and the rover). Remove the destructive-or-modifier item from *Open at planning*.

## Notes

- Not design-heavy: it writes up what the other tasks measured. If a number is missing from their `### As built`, measure it the way they counted. Do not estimate it.
- A recommendation is not a ruling: the person settles *Operations written by a consumer* (D-8's own *Decided by*).
- Docs only. No README change. Run `finish` from inside the worktree.
