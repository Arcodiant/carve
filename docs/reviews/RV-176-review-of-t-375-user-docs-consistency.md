---
description: >-
  Review of T-375: user docs consistency
---
# RV-176 — Review of T-375: user docs consistency

**Status:** Answered

**Reviews:** T-375

**Round:** 1

**Previous:** —

**Diff:** ec3e6428499c901bb1cd1e074fe237ce668c0aa1 against 593bd1a4

**Reviewer:** Claude Opus 5.5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### select's `boundary` flag is still missing from the flag list

Where: `guide/asking-the-mesh.md:8`. Rubric: correctness / completeness of the change against its Scope (the
Scope's `guide/asking-the-mesh.md` item is the select flags). The diff adds `manifold` and `nonmanifold`, but the
vertex flag `boundary` (on an open edge) is served too: `src/Carve.Core/MeshQuery.cs:327`, and `select`'s own text
names it (`src/Carve.Server/SelectTool.cs:30`). No guide page names `boundary` (grep finds none), so the list the task
set out to make complete still leaves out one of the six flags the line lists from.

**Outcome:** fixed (guide/asking-the-mesh.md names `boundary`, and groups the flags by kind)

### Two facts about the layered crate left README.md and live nowhere else

Where: `README.md` (the removed layer paragraph, old line 34); `guide/materials.md:23` is where it would go. Rubric:
nothing removed was the only place a fact lived. The removed paragraph said that `samples/crate-layered.carve` is "a
0.6 m planked crate with 8 cm bands and 5 cm corner posts" and that `scripts/run-layered-scenario.ps1` rebuilds it
through the tools and checks every layer. `guide/materials.md` describes the sample only as "a crate ... a green
`paint` layer on eight planks and a `dirt` layer by occlusion"; no page in `guide/` names
`run-layered-scenario.ps1` or `scenario-layered`'s rebuild of the sample (grep finds neither outside
`guide/building.md`'s suite list). Every other fact in the paragraph (blend modes, the flatten's size rule, the layer
and mask views) is on `guide/materials.md`.

**Outcome:** fixed (guide/materials.md gives the crate's size and the scenario script)

### `guide/README.md`'s Building line still says nothing of what the page covers

Where: `guide/README.md:9`. Rubric: the Scope's `guide/README.md` item ("each page's line names what the page
covers"). Every carve page's line now has its summary, but `[Building, versions and test suites](building.md)` is
still a bare link, while the page also covers the update check (`UpdateCheck=false`) and `scripts/verify.ps1`, which
its title does not name. The As built's "every page's line says what it covers" is not quite so.

**Outcome:** fixed (the line names the version, the update check and the suites)

## Summary

Checked against the source: the `verbosity` lists in `guide/dense-meshes.md` match every tool built with
`WithVerbosity` (68 tools in `guide/tools.md`, every one in exactly one list), and `section`, `measure` and
`cast_ray` take none; `guide/building.md`'s suites are `tests.json`'s 44 with the right tiers (`core-timing` Release
and exclusive); `clear` pushes `Model.Empty`, which holds no relationships, so the modelling page is right; the
`manifold`/`nonmanifold` flags and the bevelled-block description match `MeshQuery` and `BevelSampleTests`; the
samples named exist; no tracker id or ruling is left in `README.md` or `guide/`; the 1024 flatten is "10 s" on both
pages. `BevelToolTests` holds the same `Assert.Contains("bevel " + Example, ...)` against `guide/cutting.md`, as
strict as before. `QuickReferenceTests` and `BevelToolTests` pass (24), `cairn lint` is clean. Three small gaps: the
`boundary` flag, two crate facts lost from the README, and the Building index line.
