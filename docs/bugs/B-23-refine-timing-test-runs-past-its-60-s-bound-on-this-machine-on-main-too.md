---
description: >-
  core-regression's RefineTimingTests.A_refine_near_the_budget_takes_well_under_a_minute now takes 72-119 s against its 60 s bound, alone and under load, on main at 0.26.5 as well as on M-36, so every finish that requires core-regression fails on it. Possibly a refine slowdown: find the commit where the time rose. Raising the bound, speeding refine up or moving the test's tier is the person's call, here.
---
# B-23 — Refine timing test runs past its 60 s bound on this machine, on main too

**Status:** Open

**Severity:** Major

**Milestone:** — (off-milestone)

**Verify:** core-regression

## Symptom

`Carve.Core.Tests.RefineTimingTests.A_refine_near_the_budget_takes_well_under_a_minute` (suite `core-regression`,
`tests/Carve.Core.Tests/RefineTests.cs`, about line 302) refines to 158,699 new vertices and asserts it takes under 60 s.
Measured times:

| When | Where | Time |
|---|---|---|
| T-282 (quiet machine, alone) | its branch | 41 s (T-282's notes) |
| 2026-12-02 | M-43, under load | 68.5 s (M-43's retrospective) |
| 2026-12-03 | T-306, full verify under load | 99.8 s, 92 s |
| 2026-12-03 | T-306, alone, `--fresh` | 52.7–59.4 s for the whole suite (passed) |
| 2026-12-09 | M-36 verify, under load | 92.7 s |
| 2026-12-09 | M-36, alone, `--fresh` | 71.9 s, 80.1 s |
| 2026-12-09 | `main` at 0.26.5 (`354604c4`), alone, `--fresh` | 76.7 s |
| 2026-12-10 | M-36 after its rebase onto main, under load | 94.0 s, 119 s |
| 2026-12-17 | M-11's T-339, full verify, then twice `--fresh` | 75 s, 60 s, over |
| 2026-12-17 | `milestone/M-11` at `294dc7ce` (no T-339), alone | 82.4 s |
| 2026-12-17 | T-339, `--fresh`, no test run beside it (CPU 8-55%) | 64.0 s |

A lone `--fresh` rerun no longer clears it, so every `finish` that requires `core-regression` fails on it.

**2026-12-18:** the person had the test skipped (`[Fact(Skip = ...)]`, citing B-23) during M-11. Fixing
this bug includes taking the skip out.

## Cause

Not known. Treat it first as a possible refine slowdown: find the commit where the time rose (bisect from T-282's 41 s),
and check whether open [T-297](../tasks/T-297-refine-holds-its-tolerance-on-the-flipped-result-displace-moves.md) bears on it.
Machine load is part of it: the time under a full verify is 20–40 s above the time alone.

## Fix

For the person, with the measured figures: raise the bound, speed refine up, or move the test to another tier
(a T3 heavy suite). M-36 changed neither the bound nor the tier.

## Verified by
