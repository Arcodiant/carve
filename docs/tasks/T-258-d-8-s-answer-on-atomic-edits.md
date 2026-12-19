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

### As built

Run on Claude Opus 5.5 (`claude-opus-5-5`), one agent. Docs only: D-8, D-5 and M-14's file; no code, no README or guide change (nothing an agent can reach changed).

- **D-8, *Every edit is a sequence of atomic operations*:** the atom set as built (one line each), the edits moved, and one table of every edit's lines before and after split into atom, refusal and decision lines, counted one way by a throwaway script (kept outside the repo) over `git show f10a6820` (M-39's start) against the tree after T-257. Totals for the 17 existing edits: 1,286 to 1,263 lines, atoms 54 to 64, refusal 126 to 121, decision 1,106 to 1,078; the bevel 167, of which 9 atom and 13 refusal. My counts differ from T-253's and T-254's by a line or two per edit (their atom-line tokens differed slightly) and from T-255's refusal count (20 with guards, 13 without); the doc says so. Also subdivide's time (T-253, about 1.3x, the person's ruling), what the atoms caught in the bevel (nothing at run time, T-255), shorter and safer (not measurable for shorter; safer by construction only), and its firmness: **Leaning · Invariant**, *Enforced by* `EditGoldenTests` and `AtomsOnlyGuardTests`. I kept it Leaning, not Settled, because its own *Would change if* is met in part.
- **D-8, *Operations written by a consumer*:** stays **Open**. The case and a recommendation, not a ruling: do not build it now (atoms are about 5 percent of an edit; the 85 percent that is geometric decision needs a general language, and the bevel needed kernel additions a consumer could not have made). Nothing was put to review: the spec settles that this is a recommendation for the person.
- **D-8, *GPU acceleration*:** one line, the whole-array tier not named and still waiting on T-184.
- **D-5:** *Destructive or modifier* moved from Open questions to a decision, *A bevel is a destructive edit*, Leaning (M-39's planning, 2026-11-28) · Guideline, *Would change if* none recorded. It notes M-14 builds segments and rounds on M-39's bevel under M-14's own rulings (segments 1 to 8, circular, no profile argument; any-vertex corners; rims inherit always), and the two facts M-14 needs (T-255's `Split` marking both pieces; T-257's one-hard-edge rim not creasing in `Shading.Corners`).
- **M-14:** a dated *Landed in M-39* note under *What this milestone delivers*, with the same two facts; the destructive-or-modifier item removed from *Open at planning*. Every ruling M-14 already records is untouched.
- Rulings cited as their makers made them: the subdivide 1.3x acceptance is the person's (T-253); `Place`'s `remade` stencil (T-251) is Waystone's filter's.

**Not checked:** the other edits' speed on the atoms (never measured in M-39); my line rule against a hand count of every method (signatures were printed and checked to be the intended methods).
