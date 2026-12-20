---
description: >-
  Bevel's chamfer takes a face mask from one source face
---
# B-34 — Bevel's chamfer takes a face mask from one source face

**Status:** Fixed

**Severity:** Minor

**Milestone:** M-30

**Verify:** core-unit, server-unit

## Symptom

Finding 1 of [RV-173](../reviews/RV-173-review-of-m-30.md): M-39's bevel makes a chamfer or corner patch take a colour,
material or group only where every face it was cut from has it, but M-30's face-mask carry still copied the mask from
one source face, the lower id. Whether a bevelled chamfer was masked depended on face numbering: on a box, masking
face 0 and bevelling the edge it shares with face 2 masked the chamfer, which had no group or material; masking face 2
instead left it unmasked. (Finding 2, a Nit: M-11's texts still said a model with a relationship is saved as version 14,
though one that also has a layered material is now 15.)

## Cause

`LayerRegistry.FaceMasks` carried with `LayerRules.CopyFromSourceFace`, which ignores `FaceOrigin.ValuesFrom`, the
source faces bevel names for its chamfers and patches (`MeshBevel.cs`). Its comment claimed masks were "carried as
Groups are".

## Fix

`FaceMasks` now carries with `LayerRules.SharedGroups`, made generic over the value so groups and masks share one path:
a face made with `ValuesFrom` is in a mask only where every one of those faces is, and every other op (no `ValuesFrom`)
still copies its source face's. The comment is true. The version texts in `RelateTool` (two), `SaveTool`, `HelpTool` and
`guide/parts.md` now say 15 for a layered material, and `save`'s description says so.

## Verified by

`BevelTests`: `A_chamfer_is_masked_only_where_both_its_faces_are` (mask front only, top only, both: the chamfer is
masked only for both, whichever face has the lower id; the first case failed before the fix) and
`A_corner_patch_is_masked_only_where_all_its_faces_are` (failed before the fix). `cairn bug B-34 verify`
(core-unit, server-unit).
