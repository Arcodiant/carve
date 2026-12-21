---
description: >-
  Re-review of T-375: RV-176 answers
---
# RV-177 — Re-review of T-375: RV-176 answers

**Status:** Answered

**Reviews:** T-375

**Round:** 2

**Previous:** RV-176

**Diff:** 2be90fa5d454f28ebe4c337f6c484c516ca5bc40 against 593bd1a4

**Reviewer:** Claude Opus 5.5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings

### The flags grouped by kind now leave out the face flag `open`

Where: `guide/asking-the-mesh.md:8`. Rubric: correctness (the fix commit's own wording against the source).
Grouping the flags by kind ("edges `open`, `manifold`, `nonmanifold`; vertices `unattached`, `boundary`, on an open
edge; faces `non_planar`") now says faces have only `non_planar`, but `open` is a face flag too ("it has an open
edge"): `src/Carve.Core/MeshQuery.cs:357` lists it for faces and `src/Carve.Server/SelectTool.cs:35` names it. The
old ungrouped list did not make this claim; the grouped one reads as if `faces where open` were refused. (`up`,
`down` and `sides` are on the next line, so only `open` is missing.)

**Outcome:** fixed

### RV-176's outcomes are not in the form `cairn lint` accepts

Where: `docs/reviews/RV-176-review-of-t-375-user-docs-consistency.md` (the three `**Outcome:**` lines). Rubric:
7, tracker hygiene (`cairn lint` is clean). Each outcome is `fixed (...)` with a parenthetical, and `cairn lint`
reports four problems: each outcome "isn't fixed, skipped: <reason> or no change needed: <reason>", and the item is
`Answered` with three findings counted as having no outcome. Plain `fixed` (the detail can go in the task's
As built, where it already is) clears them.

**Outcome:** fixed

## Summary

The three RV-176 answers hold in substance. `boundary` is named as a vertex flag on an open edge, as
`MeshQuery.OnOpenEdge` (edges with one face) and `select`'s text define it. `guide/materials.md` now carries the
0.6 m crate, 8 cm bands, 5 cm corner posts and `scripts/run-layered-scenario.ps1` as origin/main's README had them;
"eight planks (two a side)" matches the sample's eight paint faces and the README's "two planks a side", and the
script does run `scenario-layered` (which builds the crate through the tools and holds it to the sample byte for
byte) and then `Carve.LayeredLoad.Tests`, as CLAUDE.md's rows say. The Building line's version from git tags, update
check with its off switch, and suites by tier match `guide/building.md`. Two small things: the regrouped flag list
drops the face flag `open`, and RV-176's outcome lines fail `cairn lint`. Build is clean, `QuickReferenceTests`
pass (4).
