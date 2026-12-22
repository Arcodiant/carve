---
description: >-
  Fifth re-review of M-45
---
# RV-197 — Fifth re-review of M-45

**Status:** Answered

**Reviews:** M-45

**Round:** 6

**Previous:** RV-193

**Diff:** 8424547dd0af870e91e1f33d853f5f52cb207d89 against origin/main

**Reviewer:** claude-opus-5-5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings

### `CARVE_CUTS_ONLY` naming a stage from another suite's share says it "is no stage"
**Where:** `scenarios/Carve.Scenario.Cuts/CutsScenario.cs` (the `Except(names)` loop)
**Rubric:** correctness
**Severity:** nit
Since the merge, `names` holds only the selected suite's stages. So `CARVE_CUTS_ONLY=BulgeStage` under `--Cuts:Stages=base` notes "CARVE_CUTS_ONLY names 'BulgeStage', which is no stage: HolesStage, ...". `Note` adds a failure, and the run then fails with nothing run. Failing loudly is right: a break run aimed at the wrong suite should not pass empty. But the message says a real stage does not exist. It could say the stage is not in this suite's share, and name the share.
**Outcome:** skipped: CARVE_CUTS_ONLY is a scenario-side debug variable, never set by a suite, and a stage from another suite's share already fails the run as it should; only the message's wording would change, which is not worth a further review round before the merge

## Summary

Round 6 of M-45's review, read at a15663f5. M-45 is now rebased onto `origin/main` 0c392215. Since then `origin/main` has gained only 831f84f3 ("cairn: start M-48", tracker only). Read: RV-193 with its answers; the fix commits 8cd77548 and 01485ed0; and the branch against `origin/main` for the server tool list, `HelpTool`, `EveryToolStage`, `ToolHarnessTests`, `guide/`, the Cuts project, `CutsStages`, `CutsScenario`, `tests.json` and CLAUDE.md. Nothing was run. The rebase's verify ran 50 suites with none failing, and the bulge suite took 175 s on the runner.

The rebase kept both sides:
- **Tools:** `CarveServer`'s `WithTools` has main's 70 `Create()` calls plus `BulgeTool`, and nothing else changed. `ToolHarnessTests` goes from 72 to 73, with "T-357's bulge" added to main's comment. `HelpTool`, `EveryToolStage` (the `bulge` name and its four calls), `guide/tools.md` (one row), `guide/README.md` and `guide/dense-meshes.md` only add `bulge` to main's lists.
- **Cuts stages:** `CutsStages.All` keeps main's `RoundsStage`, `AnyVertexStage` and `SolidifyStage` in main's place, and puts `BulgeStage` and `DishStage` after them. `For("base")` excludes only those two by type, so main's three stages run under `base`, and every stage is still in exactly one suite.
- **`CARVE_CUTS_ONLY`:** main's filter now applies within the selected share. With the selection unset it behaves as it did on main. A name outside the share fails the run (see the finding for the wording).
- **The Cuts project:** it keeps main's `FinishWorld.cs` and `FinishJudge.cs` links and adds M-45's `CheckerColours.cs` and the two samples.
- **`tests.json`:** the only changes against main are the three Cuts suites. All three list main's two Finish inputs.
- **CLAUDE.md:** a word diff against main shows additions only. The Cuts row adds `BulgeStage`, `DishStage`, the section frames and the `--Cuts:Stages=` paragraph, and keeps main's text. The `samples/` row appends `crt-face.carve` and `key-top.carve` after main's last entry.
- **No conflict markers:** none anywhere in the tree (`git grep` for `<<<<<<<`, `=======` and `>>>>>>>` lines, Markdown included).

How RV-193's four answers held:
- **Verify lines too narrow (minor): holds.** T-358 is now `scenario-cuts, scenario-cuts-bulge`, T-359 `scenario-cuts, scenario-cuts-dish`, and T-393 all three. Each covers the base stages its shared-file changes reach.
- **`origin/main` moved on (minor): holds.** 8cd77548 adds `FinishWorld.cs` and `FinishJudge.cs` to the bulge and dish suites, and `scenario-cuts` keeps them from main. Base's `est-seconds` is now 80, against 78.4 s measured on the rebased branch with main's three stages.
- **Bulge margin and CLAUDE.md's claim (minor): holds.** The CLAUDE.md row and T-395's As built now say the times were measured quiet: base about 80 s, dish about 70 s, bulge about 110 s. They say bulge would be about 199 s at the noted 1.8 times load, and that the person accepted that margin on 2026-12-22. The runner's 175 s is under 200 s.
- **"In one of their own" wording (nit): holds.** The changelog and the milestone line now say the bulge stage and the dish stage each have a suite of their own, with their section frames inside them.

New: 1 finding, a nit. It is not a blocker.