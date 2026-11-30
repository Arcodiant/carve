---
description: >-
  Review of M-35 round 5, checking RV-118's answer
---
# RV-119 — Review of M-35 round 5, checking RV-118's answer

**Status:** Answered

**Reviews:** M-35

**Round:** 5

**Previous:** RV-118

**Diff:** c56266d7d5f1e3f7a1da342d4b497d623ee6ee20 against origin/main

**Reviewer:** one fresh reviewer, claude-opus-5-5, checking RV-118's answer

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings

### F1 — A rerun that places its mesh with `open(mesh: ...)` is not held to the face budget

**Where:** `src/Carve.Server/RunScriptTool.cs:423`

**Rubric:** correctness (a ruled budget, M-35 *Decided at planning*: 250,000 faces "of the meshes the run created"; D-8 *Budgets*)

**Severity:** Major

The fix adds a mesh to `defined` only for `define_mesh` and `primitive`, on the premise that they are the only tools that place a mesh by name. They are the only callers of `ModelStore.Define`, but `open` with `mesh` also places a mesh by name: it "replaces the model's mesh of that name, or is added when the name is new" (`OpenTool.cs:13`, through `Model.WithMeshFrom`). On a first run the name is new, so `Created` counts it. On a rerun the script owns the name, so ownership lets the replace through (`Own`, line 289), and `before` already has the name, so `Created` skips it. Later edits to it are skipped too. This is F1's shape again, with a third tool. Scratch probe (a test in a copy of `7ae4981c` outside the worktree): save a one-quad mesh `b0` as `small.carve`, subdivide it to 262,144 faces and save that as `big.carve`, then `delete_mesh` it. `o.carvescript` is `param src = "small.carve"` then `open(path: src, mesh: "b0")`. A fresh run at `src` `big.carve` is refused for the budget. A run at `small.carve` followed by a rerun at `big.carve` passes and keeps `b0` at 262,144 faces (`"replaced":["b0"]`). The same reasoning lets a rerun open a small `b0` and then subdivide it past the budget. Fix: count `open` when its `mesh` argument is given, as for `define_mesh` and `primitive`. Correct the comment at line 421, and add the rerun case to `RunScriptLanguageTests`.

**Outcome:** fixed

How: one rule in one place instead of a list of tool names: `ModelStore` tells the run (`Placed`, set by `RunScriptTool.Start`) each name a step places a mesh under, new or replacing, in both `Define` overloads and `OpenPiece`, and the run adds it to `defined`, so `open(path, mesh: ...)` counts as `define_mesh` and `primitive` do and stays counted through later edits (the tool-name check and its comment at line 421 are gone). Counting `open mesh=` is Waystone's filter's answer, not the person's, for the person to confirm or overturn. Whole-model `open` of names new to the model is still counted, and a hand-made mesh a whole-model script only edits after its `open` still is not. Test: `The_face_budget_counts_the_mesh_a_rerun_places_with_open_mesh` in `RunScriptLanguageTests.cs` (a fresh run at a 262,144-face file is refused; a run at the small file, then a rerun at the big one, is refused naming the budget and line 2 and keeps nothing; failed without the fix, passes with it); the three other face-budget tests still pass. Statements checked (every `*Tool.cs` on the server, by the `ModelStore` call it makes): placing by name, now counted through the store: `define_mesh`, `primitive` (`Define`), `open` with `mesh` (`OpenPiece`, its one name; kept levels sit on that part). Whole-model `open` and `clear` restart the model (`OpenModel`, `Clear`): counted by `before`, as the reviewer judged. Editing a mesh under its own name (`Edit`, `Restyle`, `Reshade`, `Rework`, `SetWeights`, `Weigh`), so no new name: M-10's `rotate`, `scale`, `mirror`, and `move`, `delete`, `bridge`, `extrude`, `knife`, `loop_cut`, `merge_faces`, `plane_cut`, `subdivide`, `tessellate`, `displace`, `set_colour`, `mark_edges`, `define_group`, `set_material`, `set_shading`, `set_uvs`, `project_uvs`, `unwrap`, `define_target`, `delete_target`, `set_weights`, `weigh`. Through `Change`, none places a mesh: `delete_mesh` and `detach` remove a mesh or a record, `define_part` and `keep_level` change parts and levels. No mesh at all: `define_material`, `define_skeleton`, `define_clip`, `delete_clip`. Nested `run_script` shares the run and its store, so its placements count. Refused as statements: `undo`, `save`, `save_script`, `export`, `bake`, `render`, `render_glb`, `select`, `check`, `help`, the `get_` tools. An extension's tool can place a mesh only through the same `ModelStore` calls, so it is counted too.

## Summary

I read `git diff 6423f760..42ffdc20 -- src tests`, `RunScriptTool`'s `Own`, `Created`, `Finish` and `Host.Call`, the M-35 budget ruling and RV-118 F1. All tests ran in a copy of `7ae4981c` made with `git archive` outside the worktree.

- **F1's case:** closed. `The_face_budget_counts_the_meshes_a_rerun_rebuilds_with_primitive` passes at HEAD, refusing the n-3 rerun and leaving `Store.Current.Model` as before.
- **The new tests without the fix:** the primitive test fails against `6423f760`'s `RunScriptTool.cs`. The opened-hand-made-mesh test passes there. It fails only against `cde2de88`'s broader version, so it guards the narrowing and does not test F1. That is correct as a regression guard.
- **Other tools that make a mesh by name:** `ModelStore.Define` is called only from `DefineMeshTool.cs:183` and `PrimitiveTool.cs:111`. The other callers of `Model.With` either edit a mesh in place under its target's own name (`ModelStore` lines 169-407) or are not script statements (`export`, `bake` and `GraphBakes`, all refused). M-10's tools (`primitive`, `mirror`, `scale`, `rotate`) add no new name except `primitive`. `open` with `mesh` is the exception (F1 above).
- **Nearby code:** `defined` is used only by `Created`, and `Created` only for the budget, so ownership, the record and `Finish` are untouched. The 96 `RunScript`, `Rerun` and `Script` tests in `Carve.Server.Tests` pass at HEAD.
- **Whole-model `open` of names new to the model:** the run counts those meshes. This matches the ruling. The run put them in the model, `Own` records them as the run's own (`frame.Made`), and a rerun replaces them, so they are meshes the run created. It is not a finding. A name the model already had is not counted after a whole-model `open`. That is the fixer's deliberate reading, pinned by its second test.
