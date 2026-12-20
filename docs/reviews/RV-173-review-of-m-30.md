---
description: >-
  Review of M-30
---
# RV-173 — Review of M-30

**Status:** Answered

**Reviews:** M-30

**Round:** 6

**Previous:** RV-172

**Diff:** f431e6d5ddf42d332562066b6ab0dcd0f8f9f36c against 42975c059d836ef35f92b29067512cb068546802

**Reviewer:** claude-opus-5-5 (one reviewer: the rebase onto M-39, M-11 and 0.29.0)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: integration (claude-opus-5-5)

### A bevel's chamfer takes a face mask from the lower-id face only, where groups, colours and materials need both faces
**Severity:** Minor
M-39 (T-255) moved the face layers a bevel touches onto `FaceOrigin.ValuesFrom`: `Colour` and `Material` now use `LayerRules.AgreeAcrossFaces` and `Groups` uses `LayerRules.SharedGroups`, so a chamfer or corner patch takes a value only where every face it was cut from has it. M-30's `StandardLayers.FaceMasks` (`src/Carve.Core/LayerRegistry.cs:276-285`) was written before that and still uses `LayerRules.CopyFromSourceFace`, which reads `origin.Face` alone. `MeshBevel` sets `origin.Face` to `Math.Min(f1, f2)` for a chamfer and to `around.Min()` for a corner (`src/Carve.Core/MeshBevel.cs:154`, `:169`). So whether a chamfer is masked depends on which neighbour has the lower face id. The doc comment "carried as Groups are" is no longer true. Extrude, knife, subdivide and the rest set no `ValuesFrom`, so those ops are unchanged; bevel is the only one affected. No test covers bevel with a face mask.
Failure scenario: (checked with a probe on this tip) take a 1 m box, put face 0 alone in a face mask `m`/`p`, a group and a material, and bevel the edge between face 0 and face 2. The chamfer is in the mask, but not in the group and has no material. Mask face 2 instead and bevel the same edge: the chamfer is not in the mask. On the crate, bevelling a painted plank's edge against the frame paints the chamfer or leaves it bare depending on face numbering, and the render shows a painted strip on some bevels only. Fix: a shared-masks rule like `SharedGroups` (the intersection over `ValuesFrom`, falling back to the source face), plus a test that bevels between a masked face and an unmasked one in both id orders.
**Outcome:** fixed

Fix: B-34: LayerRegistry carries FaceMasks with LayerRules.SharedGroups, M-39's rule for groups, so a chamfer or corner patch is masked only where every face in its ValuesFrom is; BevelTests cover the front-only, top-only, both and three-face corner cases, and the one-face cases failed before the fix.

### M-11's texts still say a model with a relationship is saved as version 14
**Severity:** Nit
`src/Carve.Server/RelateTool.cs:34` ("A model with a relationship is saved as Carve file version 14"), `src/Carve.Server/SaveTool.cs:97` ("A model with a relationship (relate) is saved as a version 14 file") and, less absolutely, `RelateTool.cs:14`, `src/Carve.Server/HelpTool.cs:40` and `guide/parts.md:15` ("saved in the Carve file (version 14)"). Since d7a4f3ad, a model that has a relationship and a layered material is written as version 15 (`CarveFile.cs:301`). `save`'s description says nothing about version 15 or layers, so an agent reading the tool texts has no account of the 15 file. `CLAUDE.md:68` and `guide/materials.md:23` are right.
Failure scenario: an agent relates two parts of the layered crate and saves. Following `relate`'s text, it hands the file to something that reads version 14 (or checks `"carve": 14`), and the file is 15. Fix: "version 14 (15 when a material also has layers)" in those places, and one sentence on version 15 in `save`'s description.
**Outcome:** fixed

Fix: B-34: RelateTool, SaveTool, HelpTool and guide/parts.md now say a model with a layered material is saved as version 15.

## Summary

A review of the rebase of M-30 onto 42975c05 (M-39 bevel, M-11 relationships, 0.29.0) and of d7a4f3ad and b1401458. Two findings: one Minor (a bevel's chamfer and face masks) and one Nit (M-11's "version 14" texts).

The range-diff loses nothing. 59 commits are `=`, and 7 are `!` only where the conflict sides meet. The two commits that range-diff could not pair, T-269 (50f79127 to dca1ee56) and B-30 (30b3cab5 to 7c4613ba), are the same change once line endings are ignored: before the rebase they rewrote all of `CLAUDE.md` from LF to CRLF, and now they do not. I also compared every file's added and removed lines both ways. M-30's diff on b467a839 against its diff on 42975c05 differs in only 11 files, and upstream's diff against the rebase's own differs in only 9. Every difference is one of these: the 14-to-15 renumbering, the tool list and tool count gaining `bevel`, `relate`, `unrelate`, `measure` and `cast_ray` beside the three layer tools, the `GeneratedFileTests` exclusion list holding both `rover-related.carve` and `crate-layered.carve`, the samples row in `CLAUDE.md` holding both, the `_relationships` argument in `Model`'s two new constructors, and the crate sample gaining `"relationships": []`. `README.md`, `guide/tools.md` and `tests.json` merged with nothing dropped from either side.

The version-15 format is right. `ReadableVersions`, the read gate and `HoldsParts` take 15. The writer picks 15 for any layered material before it checks relationships, and writes `relationships` (empty if need be) at `>= RelationshipsVersion`. The reader requires `relationships` and `generated` at 15, as the writer always writes them. Material, mesh and level keys gain `layers` and `face_masks` at `>= LayersVersion` only, so a layered file stamped 14 is refused (`A_version_14_file_does_not_take_layers`), and a version 14 relationships file still reads (`rover-related.carve`, `RelationshipTests`).

Both directions of the Model merge hold. Every `Model` constructor in `WithLayers`, `WithFaceMasks`, `WithMaterial` and the layer methods passes `_relationships`. `RelationshipTests`' table now covers `WithLayer`, `WithLayerMoved` and `WithoutLayer`, and `A_layered_model_with_a_relationship_is_version_15_and_keeps_both` round-trips both. M-11's paths touch neither materials nor styles. `relate`, `unrelate`, `measure` and `cast_ray` only read geometry, so they do not interact with face masks. Bevel carries face masks through `MeshEditor` as every other op does, and only the rule for its chamfer differs (finding 1).

I ran the Core tests for MaterialLayer, Relationship, CarveFile, GeneratedFile, AttributeLayer and Bevel: 291 passed. The bevel scenario I ran as a throwaway probe outside the repo. I did not run the server or heavy tiers.
