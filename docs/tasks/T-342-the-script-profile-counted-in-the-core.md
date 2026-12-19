---
description: >-
  Carve.Core counts a script run's steps by line, fn and part, each total and direct, with a host hook for faces and placement flags
---
# T-342 — The script profile, counted in the Core

**Status:** Open

**Pri:** P1

**Milestone:** M-46

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit

**Perf:** skip: Carve declares no heavy suites

## Goal

The script interpreter counts where a run's steps went: by script and line, by `fn` and by part function, each as a
total (everything done while it ran, nested calls included) and as work done directly. It gives the host a way to
charge faces and to flag a placement, so the server tasks only report what the Core has counted.

## Scope

- **A profile type in `src/Carve.Core/Scripts/`** (say `ScriptProfile.cs`), carried by the shared `ScriptSteps` so a
  nested run (`ScriptInterpreter.Run(..., steps)` called again by the host) counts into the same profile. Counts are
  always kept; there is no switch in the Core.
- **What is counted**, under M-46's decisions (the milestone file, *Decided at planning*):
  - per **place** = (script, line): `runs` (times a statement on that line started), `steps` (every step taken from
    its start to its end: its block's bodies, the fns and part bodies it calls, a nested script it runs), `self` (the
    steps charged to syntax nodes on that line), `faces` (charged by the host, below);
  - per **fn** and per **part function**: `calls`, `steps`, `self` (steps taken while it is the innermost fn or part),
    `faces`;
  - per **nested script** run: `runs`, `steps`, `faces`;
  - for a place statement, the host's flag per placement: `built`, `instance` or `kept` (T-345 sets them; this task
    adds the API and tests it with a fake host).
- **Recursion and re-entry** count a total once: a fn or line already active further up the stack adds its `steps`
  only at its outermost activation, so no total can exceed the run's steps. `self` sums are exact: the `self` of every
  place adds up to the run's steps.
- **Which script a line is in**: `ScriptInterpreter.Run` takes the script's name (an overload; the old ones keep
  working with a default). The name is what the server shows (`T-344` decides its text: a file name, or `source`).
- **The host hook for faces**: a call the host makes after a tool call or place (say `steps.Profile.Faces(long
  delta)`), charged to the innermost active line, its `self` and every active line's, fn's, part's and script's total.
  A signed delta: a statement that removes faces shows a negative figure, so the face totals equal the budget's count.
- **A ranked view** the server serialises: places ordered by `steps` descending, then `faces` descending, then
  script order and line; fns and parts in the order first called. Deterministic: two runs of one script give equal
  profiles.
- **When the run stops** on the step budget, the profile is complete up to the failing step, and names the place
  where it stopped (`stopped`).
- **Tests** in `tests/Carve.Core.Tests/Scripts/` (`ScriptProfileTests.cs`, unit tier), each with its numbers worked
  by hand in the test:
  - a loop of N passes over a body of known cost: the `for` line's `steps` and each body line's `runs` and `self`;
  - a fn called from two lines: its `calls`, `steps` and `self`, and each caller line's `steps` including it;
  - recursion (a fn calling itself to depth 5): totals not doubled;
  - a part body built by a fake host's `Build`, and a fake host charging faces and flags: totals and per-place figures;
  - two scripts, the second run by the fake host as a nested run: lines keyed by their own script;
  - the step budget crossed by a cheap line after an expensive loop: `stopped` is the cheap line, the loop ranks first,
    and the sum of `self` equals the steps taken;
  - every `self` summing to the run's steps on each of the above.
- **Cost**: time the planning probe's script (below) with and without the counts. Record both in `### As built`.
  Add no timing test.
- **D-8**: add a paragraph *Profile* under *Budgets* saying what is counted and how (the bullets above), as Settled ·
  Rule, citing M-46's planning.

## Notes

- **Design-heavy, and others build on it**: the counting rules and the API are what T-344 and T-345 report. Write the
  API and the rules in `### As built` for them: the type and member names, how a host charges faces and flags a
  placement, and the script-name overload.
- Steps are counted exactly as today (`Step(at)`); this task adds attribution, never changes what a step is or the
  budget. `ScriptInterpreterTests`' existing budget tests must pass unchanged.
- The planning probe: the interpreter ran 934,414 steps (a 3,000-pass loop each building a 60-item list) in about
  130 ms on this machine (Release, 2026-12-18). Keep the counting to array or dictionary increments per step. If the
  counts cost more than 10 % on that script, report it to the person rather than land it.
- A rule the spec does not settle (an attribution case the bullets do not cover) goes back to the person, or is taken
  in its strictest form and written in `### As built` for them to confirm.
