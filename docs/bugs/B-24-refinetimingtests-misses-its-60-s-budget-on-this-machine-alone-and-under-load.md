---
description: >-
  RefineTimingTests misses its 60 s budget on this machine, alone and under load
---
# B-24 — RefineTimingTests misses its 60 s budget on this machine, alone and under load

**Status:** Open

**Severity:** Major

**Milestone:** — (off-milestone)

## Symptom

`core-regression`'s `RefineTimingTests.A_refine_near_the_budget_takes_well_under_a_minute` (`tests/Carve.Core.Tests/RefineTests.cs`)
fails its 60 s budget on this machine (Xellotath), on 2026-12-17, during M-11:

- in T-339's verify: 75 s (full verify), then 60 s and again over budget under `--fresh`, and 64.0 s
  (158,699 new vertices) on a later `--fresh` run with no heavy test run going (CPU 8-55%, its everyday load);
- alone on `milestone/M-11` at 294dc7ce, without T-339: 82.4 s.

T-339 does not touch `Displacement` or refine. `cairn test report --since 14d` shows `core-regression` failing 41% of
its 10 runs. The memory note that called it a load-only flake that passes alone no longer holds.

## Cause

Not found. Either the machine's background load has risen, or refine has drifted past the budget since T-282
(2026-12-02). Not yet measured on an idle machine or in Release.

## Fix

The person's call: raising the 60 s budget loosens a check (CLAUDE.md, *Ask, don't land*). Otherwise, speed
refine up or measure the budget another way.

## Verified by
