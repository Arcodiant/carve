---
description: >-
  Review of M-12, round 2: checking RV-189's answers
---
# RV-191 — Review of M-12, round 2: checking RV-189's answers

**Status:** Answered

**Reviews:** M-12

**Round:** 2

**Previous:** RV-189

**Diff:** 9c433dfc913980e25ab341ee28c113c02141032c against b49c78819a3f69268b7e242ba9d5d0d83d9b8294

**Criteria:** eb792607e92659814f498dc0483cd5991c15cf95 (with D-1, D-2, D-8)

**Reviewer:** two reviewers: B-52's code fixes (claude-opus-5-5); B-53's docs, tracker and acceptance fixes (claude-sonnet-5-5)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD` with
     the tracker's docs/ left out (reviews.diff_patch_id computes it). Criteria: filled at reserve,
     a fingerprint of the reviewed item's acceptance criteria and the design decisions they cite;
     leave it as it is. Reviewer: the model or agent that reviewed. The reviewer writes one ### per
     finding under ## Findings, saying what was found and where, with an **Outcome:** line left as
     —; the implementer fills each with `fixed`, `skipped: <reason>`, `no change needed: <reason>`
     or `deferred to <ID> (owner: <who>): <reason>`, then sets **Status:** Answered. Several
     reviewers in one round write into this one file, each under its own `## Findings: <its part>`
     heading in place of ## Findings; every ### under any of them is a finding. See the cairn
     skill's references/artifacts.md and orchestration.md. -->

## Findings: B-52's code fixes (claude-opus-5-5)

### The widened overlap warning still gives "a game that moves a part" as the cause, for parts nothing moves
**Where:** src/Carve.Server/ExportTool.cs:357; also ExportTool.cs:59 (export's description) and guide/parts.md:55. **Rubric:** 1. **Severity:** Minor.
B-52 now warns for `keep` parts and for every part in `scene` mode. The reason it gives is still the T-330 one: "a game that moves a part under ModelParts draws all its levels at once". RV-189's premise, and D-1 need 14, is that a ModelParts load draws a part's `_LODn` nodes as parts whether or not the part moves. For a scene export where nothing moves (the new theory's `scene` row), the warning names the cause wrongly. A reader who moves nothing would decide the warning does not apply to them. Export's served description ("and moving parts, whose groups stand at rest") and guide/parts.md:55 ("and of moving parts") still describe the warning as covering moving parts only. B-52's Fix kept the wording "as now" and left export's description alone, so this was a choice. But the text is now wrong for two of the three cases it covers.
**Outcome:** fixed

Fixed in B-54: the warning, export's description and guide/parts.md say a ModelParts load overlaps the levels whether or not a game moves the part (engine need 14), and name the root's own levels (the engine's `PlanParts` keeps every mesh node as a part). ExportLodToolTests' two pins moved with the text.

### check's served description does not list the new inward warning, and still defines "not convex" by the one-sided rule
**Where:** src/Carve.Server/CheckTool.cs:19 and :60. **Rubric:** 7. **Severity:** Minor.
`check` now gives `collision['<part>']: every face is wound inward (inside out); ...` (LodTools.cs:61). It gives "not convex" only when the points break both orientations (`Hull.Convex`). check's description lists the collision warnings as "not convex, has more than 256 points or spans no volume". Line 60 defines "not convex" as "a point lies in front of one of its faces' planes by more than 1e-4 ...". That definition is the rule before B-52: under it, an inward-wound box is not convex. B-53 updated guide/parts.md:54 and guide/tools.md:65 to name the inward warning, so the guide and `help {"tool":"check"}` now disagree. B-52 changed no tool description other than get_parts', which is how check's was missed.
**Outcome:** fixed

Fixed in B-54: check's description lists the inward warning and defines not convex as not convex in either winding, matching `Hull.Convex` and guide/parts.md:54. No test pins the description.

Every other answer holds. Hull's far-from-origin fix uses `PolygonMesh.NewellVector` (relative to the first point). I simulated the old rule in float32 on HullTests' two boxes: 7.4e-4 against a limit of 2.2e-4, and 9.3e-5 against 4.4e-5, so the old rule fails both cases. The inward rule and its tests, the dented box and the L in both windings, and the Hull move to Core with no caller left behind all hold. So do the turned-and-scaled placement test, worked by hand and checked again here, and the morphed-model test, which fails on the old `WithPartsFrom` (only caller `Skinning.Morphed`). The rest also hold: the LodRenderTests `IsError` assertion; the `LodChain.Strip` catch, which turns into a `path:` tool error through RenderGlbTool's problems list; the limits-write error with `collisionText`; `OverBudget` through `Over`; the single get_parts sentence; and the milestone file's `### Refactor pass` record.

## Findings: B-53's docs, tracker and acceptance fixes (claude-sonnet-5-5)

### `help {"tool":"check"}` does not name the inward-wound collision warning that guide/ now describes
**Where:** src/Carve.Server/CheckTool.cs:19 and :60 against guide/parts.md:54 and guide/tools.md:65. **Rubric:** 7. **Severity:** Nit.
B-52 added `collision['<part>']: every face is wound inward (inside out); ...` (LodTools.cs:61). guide/parts.md:54 and guide/tools.md:65 say it (so the guide matches the code), but `check`'s own description in CheckTool.cs still lists only "not convex, has more than 256 points or spans no volume" and gives no example of the inward warning. The guide is cut from those descriptions elsewhere, so the two now differ. The file is B-52's (src/), outside B-53's scope; it is a B-52 follow-up.
**Outcome:** fixed

Fixed in B-54: the same change as the finding above.

Every other answer holds:
- guide/parts.md:12 is one sentence linking `#lods-and-collision`, and `## LODs and collision` exists at line 47. Line 55 carries the current text, including the over-8-levels warning.
- guide/scripts.md:69's Refused list matches ScriptsTopic.cs:93 word for word.
- Both tools.md rows link `parts.md#lods-and-collision`.
- T-332's and T-333's Verify suite ids (scenario-export, scenario-materials, scenario-parts, scenario-lods, viewer-cube, server-unit, lods-unit) all exist in tests.json.
- CLAUDE.md's rows name `LodsStep.cs`, `CARVE_LODS_FRAMES`, `lods-unit` and eight breaks. The remaining "seven breaks" in T-333's file are its dated record.
- The acceptance check at LodsAcceptanceTests.cs:86-95 ignores only `collision*` warnings and "against a budget of" ones. B-52's new inward-wound warning starts with `collision[`, so it is still ignored, and the budget wording at LodTools.cs:38 still matches.
- The `other-warning` negative is wired in both run-lods-negatives.ps1 and ReferenceRound.cs.

## Summary

Round 1's 19 answers hold. Three new findings, all from B-52's wording: export's overlap warning still gives the moving-part reason (Minor), and check's description lacks the inward warning (Minor; the docs reviewer's Nit is the same gap).
