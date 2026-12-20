---
description: >-
  Check of M-30's B-34
---
# RV-174 — Check of M-30's B-34

**Status:** Answered

**Reviews:** M-30

**Round:** 7

**Previous:** RV-173

**Diff:** 8bac136762d7c9567df5ad1691943046df02a1c9 against 42975c059d836ef35f92b29067512cb068546802

**Reviewer:** claude-opus-5-5 (one reviewer: B-34's change only)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: B-34 (claude-opus-5-5)

No findings.

## Summary

A check of B-34 (fix 0148c453, merged as 4fd5f2ab) against RV-173's two findings. Both are fixed and I found nothing new.

The face-mask rule is right for every op. `MeshBevel` is the only code that sets `FaceOrigin.ValuesFrom` (`src/Carve.Core/MeshBevel.cs:154` for a chamfer, `:169` for a corner patch), so bevel is the only op whose carry changes. Every other op leaves `ValuesFrom` null, and `SharedGroups` then falls back to `CopyFromSourceFace` as before (`src/Carve.Core/LayerRegistry.cs:103`). No standard face layer uses `CopyFromSourceFace` directly any more. Colour and Material use `AgreeAcrossFaces`; Groups and FaceMasks use `SharedGroups`. Weights, hard edges, UVs, seams and targets are vertex, edge or corner layers and do not read `ValuesFrom`.

Making `SharedGroups` generic does not change groups. With `T` = `string`, `Contains` and the `?? []` default work exactly as they did on `string[]`. With `(string Material, string Layer)` they use value equality on the tuple. Value order is the first face's, and the `FaceMasks` writer rebuilds masks in the source style's order (`:283-285`), so the order the rule returns does not matter. A face with no value, or with an empty intersection, returns false and gets the layer default `[]`, so a mask left with no face is dropped as before.

The tests pin the rule. On the box, the chamfer of edge (2,3) is face 6, cut from Front (0) and Top (4), and the old rule read `Math.Min`, which is Front. The `{Front}` case of `A_chamfer_is_masked_only_where_both_its_faces_are` therefore fails under the old rule. The `{Top}` and `{Front, Top}` cases pass under both, which shows the result no longer depends on which face has the lower id. The corner patch is face 9, cut from Front, Right and Top, and its old source face is Front. `Patch(Front, Top)` would have contained 9 before the fix, so `A_corner_patch_is_masked_only_where_all_its_faces_are` catches the old rule as well.

Nothing else is missed. The file format is unchanged: `face_masks` is written per face for layers with a faces term (`CarveFile.cs:314-315`, `:442-443`). A bevelled chamfer outside the mask simply does not appear in it, and it round-trips as written. Undo restores whole snapshots, so it does not go through the carry. The user-facing descriptions, `guide/materials.md:19` ("Face masks follow edits as a group does") and `define_layer`'s faces text (`src/Carve.Server/LayerTools.cs:75`), are now true.

The version texts match `CarveFile.cs:301`, which picks 15 for any layered material before it checks relationships. `RelateTool.cs:14` and `:34`, `SaveTool.cs:97`, `HelpTool.cs:40` and `guide/parts.md:15` all say 14, or 15 with a layered material. `save` now also says a layered model is saved as version 15, which covers a layered model that has no relationships. No other text in `src/Carve.Server` or `guide/` says version 14.

I ran the Core `BevelTests` and `*Layer*` tests: 110 passed. I did not run the server or heavy tiers.
