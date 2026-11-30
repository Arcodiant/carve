---
description: >-
  Review of M-10, round 2: checking RV-112's answers
---
# RV-113 — Review of M-10, round 2: checking RV-112's answers

**Status:** Answered

**Reviews:** M-10

**Round:** 2

**Previous:** RV-112

**Diff:** dd46aac9f23ab44f351fac2c2af8ce90014e891c against origin/main

**Reviewer:** one reviewer, claude-opus-5-5, checking every RV-112 answer and the fix diff

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: RV-112's answers and the fix diff (claude-opus-5-5)

### The new − side delta test cannot see a wrong mapping, because a scale commutes with the reflection
`tests/Carve.Core.Tests/SymmetryTests.cs:715-730`, against `src/Carve.Core/MeshEdits.cs:172-176`. Rubric 2.
- The test scales by [1.5, 1, 1.5] with `symmetric:"y"`. A diagonal scale commutes with the y reflection, so Flip·L·Flip = L.
- Dropping both `Flip`s, returning `delta(d)` on the − branch, or flipping the wrong axis twice would all pass. Only a single missing flip is caught.
- So RV-112's "fixed" holds only in part, and T-212's As built line 70 overstates it.
- Failing case: `rotate` ring 1 about z by 30° with `symmetric:"y"` and `transform_targets:true`, with a delta on a ring-3 vertex. The follower's delta should turn −30°; with the flips dropped it turns +30°, and no test sees it.

**Outcome:** fixed

How: `SymmetryTests.Transform_targets_with_symmetric_turns_the_minus_sides_delta_the_opposite_way` rotates ring 3 about z by 30° with `symmetric:"y"` and `transform_targets`, and holds the ring-1 follower's delta turned −30°. With both `Flip`s removed from `MeshEdits.cs` it fails and the other 11 pass (checked by the orchestrator on 2026-11-30, then restored). T-212's As built is corrected (e71641a2).

### The milestone retrospective's line-rule bullet is broken by the edit
`docs/milestones/M-10-shape-tools.md:140-142`. Rubric 7.
- Line 142, "and checks the box's axis-aligned edges…", now hangs off the new filter bullet as a fragment with no subject.
- The own-colour (three-way) rule is the filter's answer, but it is not listed under **Decided by Waystone's filter, not the person** (line 165), the list the person reads to confirm.

**Outcome:** fixed

How: the broken sentence is mended and the three-way colour rule (`ShapesChecks.Holds`) is listed under the decisions Waystone's filter made for the person to confirm (e71641a2).

### T-215's As built still states the deleted `Hued` rule as current, with a live HANDOFF
`docs/tasks/T-215-the-wheel-and-the-barrel-from-primitives.md:79`. Rubric 7.
- Line 79 is headed "decided by the person", describes `ShapesChecks.Hued` as "the one place", and ends with a live "**HANDOFF, for the person:**" saying the barrel's plain stretches are skipped for the hue test.
- `Hued` is gone, and `SamplesStage.cs:228` calls `Holds` on every stretch.
- Line 80 does not say that it supersedes line 79.
- Line 82 says the star-arm failure "does not occur under the nearest-Orange one", but the rule in force is the three-way one.

**Outcome:** fixed

How: line 79's `Hued` rule is marked as history superseded by the three-way rule, its HANDOFF is closed, and the star-arm line names the rule in force (e71641a2).

### The CLAUDE.md row for the Shapes scenario still says `Present` is the one line rule, and lists no `highlight` break
`CLAUDE.md:96`. Rubric 7. It says "every wireframe frame of the suite uses one line rule, `ShapesChecks.Present`". Its break list leaves out `highlight`, and `ShapesChecks.Holds` is not mentioned.

**Outcome:** fixed

How: the row names `Present` for presence and `Holds` for colour on every stretch and star arm, and lists the `highlight` break (e71641a2).

### The recovery rule is stated in two places in its old form
`CLAUDE.md:127` and `tests/Carve.ShapesAcceptance.Tests/ShapesAcceptanceTests.cs:14-16`. Rubric 7.
- Both say "a `move` or `primitive`" after the refusal.
- The code at lines 49-50 requires a refusal that is an error naming `vertices[53]`, then a `move` listing 53, a `primitive` or a `define_mesh`.

**Outcome:** fixed

How: the CLAUDE.md row and the class summary state the rule as the code does (an error naming `vertices[53]`, then a `move` listing 53, a `primitive` or a `define_mesh`, then a symmetric `scale` that succeeds) (e71641a2).

### `Holds` passes a highlighted stretch on a half-covered white line
`scenarios/Carve.Scenario.Shapes/ShapesChecks.cs:182`. Rubric 2, low severity.
- An Edge/Fill 50/50 blend, (161, 162, 163), is nearest Orange: 15,468, against 16,877 to Edge and to Fill.
- So a lit stretch drawn plain white passes if any pixel in its window lands near grey 158 to 166.
- The `highlight` break catches the fault today (192 checks; the closest pixels are about (182, 183, 183)) only because the renderer's anti-aliased values skip that band.
- The guard is empirical, and the As built does not say so.

**Outcome:** no change needed: this is the colour rule's fifth round, so the rule (Waystone's filter's answer) stands. The limit is written down instead: a `shortcut:` comment at `ShapesChecks.Holds` gives the 50/50 blend's figures and when to upgrade, T-215's As built says the same, and T-262 is filed off-milestone to harden the rule (e71641a2).

### Nit: `Present`'s summary sits on `Weakest`
`scenarios/Carve.Scenario.Shapes/ShapesChecks.cs:122-130`. Rubric 3.
- `Weakest` carries two summaries, and `Present` has none.
- The misplaced summary still calls `Present` "the wireframe line rule of every shape stage", and the comment at `SamplesStage.cs:204` names only `Present`.

**Outcome:** fixed

How: `Present` and `Weakest` each carry their own summary, which with the `SamplesStage.cs` comment names `Present` for presence and `Holds` for colour (e71641a2).

Each RV-112 answer, checked:
- **Holds:**
  - mirror's worked example;
  - the morph-target refusal test;
  - the empty faces list;
  - the shared refusal;
  - the MeshToolSupport doc comments;
  - the fold refusal text;
  - the turned wireframe skip;
  - the barrel's top views;
  - the CLAUDE.md wheel count;
  - the on-plane delta, whose test fails without the fix;
  - the primitive rules in Core, with Server answers unchanged;
  - the doc-comment duplicate;
  - `PivotSchema`;
  - the get_mesh pointers.
- **Holds in code, docs stale:** the highlight colour, the recovery check, and the one line rule.
- **Does not hold:** the − side delta mapping test (the first finding).

Run: Server tests (44 passed) and Core tests (46 passed) on the touched classes. Not run: the GPU scenario (the guard figures were taken from T-215's As built), the acceptance tests, and any mutation.

## Summary

Round 2 of the review of M-10. It checks RV-112's 18 answers and the fix diff (`git diff 121b822d..HEAD`: 723efe3b, 68fb48a2, f1df2aa8, af10eb35, 7600e40f). The fixes were narrow, so one reviewer, as strong as the strongest implementer, read the answers and the fix diff whole.
