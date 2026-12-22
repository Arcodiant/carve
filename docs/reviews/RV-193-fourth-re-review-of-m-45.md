---
description: >-
  Fourth re-review of M-45
---
# RV-193 — Fourth re-review of M-45

**Status:** Answered

**Reviews:** M-45

**Round:** 5

**Previous:** RV-187

**Diff:** cb64d5341a9fdaf372fad2df79c080f49d6e8b9c against origin/main

**Reviewer:** claude-opus-5-5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings

### T-358's and T-393's Verify no longer run the base stages their changes reach
**Where:** `docs/tasks/T-358-the-bulged-crt-face-in-the-cuts-scenario.md:17` (`scenario-cuts-bulge`), `docs/tasks/T-393-make-the-bulge-and-the-dish-legible-in-the-cuts-frames.md:17` (`scenario-cuts-bulge, scenario-cuts-dish`)
**Rubric:** honest Verify scope
**Severity:** minor
Before T-395 both lines said `scenario-cuts`, which ran every stage. Both tasks changed code that base stages run, and those stages are now only in `scenario-cuts`:
- T-358 moved `ThreeQuarters` out of `TessellateStage` into `CutsChecks.cs` (its As built, `:82`), and its commits (35388cef, f865e4eb) edit `CutsChecks.cs`, which the base stages share.
- T-393's 2711733f edits `CutsGeometry.cs`, the Cuts ray test that every base stage uses.

So each line now leaves code it changed unverified. T-395's own Verify names all three suites, so the milestone's verify still runs the base stages. Each member's line should still cover its own diff: T-358 `scenario-cuts, scenario-cuts-bulge`, and T-393 all three. T-359 (`scenario-cuts-dish`) needs `scenario-cuts` too if its `CutsChecks.cs` change (dacc27a7) reaches a base stage.
**Outcome:** fixed

Fix: scenario-cuts added to the Verify lines of T-358, T-359 (whose commits d2d809ef and 4990b041 touched CutsChecks.cs and BulgeProbes.cs) and T-393 (01485ed0)

### `origin/main` has moved on: the new suites miss main's Cuts inputs, and base's estimate leaves out main's stages
**Where:** `tests.json` (`scenario-cuts`, `scenario-cuts-bulge`, `scenario-cuts-dish`); `scenarios/Carve.Scenario.Cuts/CutsStages.cs`
**Rubric:** correctness; tests are placed
**Severity:** minor
The branch's merge base is b49c7881 (release 0.30.1). `origin/main` (c4bee99d, release 0.31.0) has since added `RoundsStage`, `AnyVertexStage` and `SolidifyStage` to `CutsStages.All`. It also links `scenarios/Carve.Scenario.Finish/FinishWorld.cs` and `FinishJudge.cs` into `Carve.Scenario.Cuts.csproj`, and main's `scenario-cuts` lists those two files as inputs. `finish` rebases onto main, and at that point:
- `tests.json` and the csproj will conflict.
- The two new suites, copied from the branch's inputs, will not list `FinishWorld.cs` and `FinishJudge.cs`. A change to either file would rebuild the project the bulge and dish stages run in, without rerunning them.
- `scenario-cuts`' `est-seconds` of 50 was measured without main's three stages. They run under `base`, since the filter excludes only `BulgeStage` and `DishStage`, which is the right design for new stages. The estimate and the two-thirds claim need measuring again on the rebased branch.

Resolving the conflict should give every Cuts suite main's added inputs, and should measure `scenario-cuts` again after the rebase.
**Outcome:** fixed

Fix: M-45 rebased onto origin/main 0c392215; main's RoundsStage, AnyVertexStage and SolidifyStage land in base, the bulge and dish suites gain main's FinishWorld.cs and FinishJudge.cs inputs (8cd77548), and base re-measured at 78 s, est-seconds 80 (01485ed0)

### The bulge suite is not shown to stay under two thirds of its timeout on a loaded runner, but CLAUDE.md says it is held there
**Where:** T-395 `## Scope` bullet 2 and `### As built` (the "Not checked" line); `CLAUDE.md`'s `Carve.Scenario.Cuts` row ("each held under two thirds of its 300 s timeout")
**Rubric:** tests cover the Scope; tracker hygiene
**Severity:** minor
The Scope asks that each suite "runs under two thirds of its timeout on a loaded runner". `scenario-cuts-bulge` measured 110 s quiet (`cairn test report`: 111.3 s wall), and its estimate of 115 s is honest. But T-395's Notes record load stretching the old run by up to 236 / 130, about 1.8 times. At that factor the bulge suite reaches about 199 s against a 200 s limit. The As built says so plainly ("Not checked ... only narrowly"). CLAUDE.md's row, though, states the two-thirds hold as a fact. Either the bulge suite is measured on a loaded runner, or the person accepts the margin and CLAUDE.md says it was measured quiet. The base suite (50 s) and the dish suite (75 s) have ample room.
**Outcome:** fixed

Fix: by the person's ruling (2026-12-22) one bulge suite stays; CLAUDE.md's Cuts row and T-395's As built give its quiet time (about 110 s), the projection at 1.8x load (about 199 s) and the person's acceptance of that margin against the 300 s timeout, and no longer claim two thirds under load (01485ed0)

### The changelog and milestone line say the bulge and dish stages share "one" suite of their own, and that there are section "stages"
**Where:** `docs/changelog/UNRELEASED.md:8`; `docs/milestones/M-45-bent-and-dished-surfaces.md:112`
**Rubric:** tracker hygiene
**Severity:** nit
Both say "the bulge, dish and section stages in one of their own". As built, the bulge and the dish each have their own suite, two in all, and the section frames belong to `BulgeStage` and `DishStage` rather than being stages of their own. The As built and the CLAUDE.md row are correct.
**Outcome:** fixed

Fix: the changelog and the milestone's T-395 line say the bulge stage and the dish stage each have a suite of their own, the section frames inside them (01485ed0)

## Summary

Round 5 of M-45's review, of T-395 (`git diff a2511a26..69b7aafc`, the reviews left out), read at 69b7aafc against `origin/main`. Read: T-395 whole, `CutsStages.cs`, `CutsScenario.cs`, `PatinaStages.For` for the pattern, the three suites in `tests.json`, the CLAUDE.md row, and the Verify lines of T-358, T-359, T-393 and T-395. Also `origin/main`'s `CutsStages.cs`, Cuts csproj and `scenario-cuts` entry, and `cairn test report`. Nothing was run. The suites ran in T-395's own verify: `cairn test report` shows the bulge suite at 111.3 s and the dish suite at 72.7 s.

The checks asked for:
- **Every stage runs in exactly one suite: holds.** `base` is `All` with `BulgeStage` and `DishStage` filtered out by type, and `bulge` and `dish` are those two alone. Together they are exactly `All`, in `All`'s order, with nothing dropped or doubled. A stage added later goes to `base` with no change here. The base stages run in the same order as before M-45, and `BulgeStage` and `DishStage` each `clear` at their start and end. So no stage depended on the other suites' stages having run first.
- **Unset, `all` and unknown values: hold.** Unset (null), empty and `all` give `All`. Any other value, including a different case such as `Bulge`, throws an `ArgumentException` that names the key and the four values. It is thrown in `RunAsync` before any stage, so the run fails rather than running nothing. This matches `PatinaStages.For`.
- **Inputs and coverage: hold on this branch.** Each suite lists the old suite's inputs: the Cuts and server closures, the linked Shed, Crate and checker files, both samples, and the two scripts. Every suite compiles the whole project, so this is right. Base listing the two samples it does not read is harmless. Nothing that was an input before has been lost. After the rebase onto main, see the second finding.
- **est-seconds: honest.** The estimates of 50, 115 and 75 s match the quiet measurements of 48, 110 and 70 s and the report's 111.3 and 72.7 s. See the third finding for the loaded margin.
- **No check, stage or frame changed: holds.** The only scenario code changed is the filter in `CutsStages.cs` and the constructor and loop in `CutsScenario.cs`. No stage file is touched.
- **Verify lines and the CLAUDE.md row:** T-395 names all three suites, which is right. T-358 and T-393 have been narrowed too far (first finding). The CLAUDE.md row describes the filter and the suites correctly, apart from the claim in the third finding.

New: 4 findings, 3 minor and 1 nit. None is a blocker.