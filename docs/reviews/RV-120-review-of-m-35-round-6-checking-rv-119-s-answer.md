---
description: >-
  Review of M-35 round 6, checking RV-119's answer
---
# RV-120 — Review of M-35 round 6, checking RV-119's answer

**Status:** Answered

**Reviews:** M-35

**Round:** 6

**Previous:** RV-119

**Diff:** 3b249e10791b7b9e9fd1414eb2a7972a40dae21b against origin/main

**Reviewer:** one fresh reviewer, claude-opus-5-5, checking RV-119's answer

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings

No findings: RV-119 F1's answer holds.

## Summary

I read `git show b4e2b435`, `ModelStore` (every public writer), `RunScriptTool`'s `Start`, `Own`, `Created`, `Call`, `Invoke` and `Nested`, and RV-119 F1. Tests ran in `git archive` copies of `36514830` outside the worktree.

- **F1's case:** closed. `The_face_budget_counts_the_mesh_a_rerun_places_with_open_mesh` passes at HEAD. With `ModelStore.cs` and `RunScriptTool.cs` taken from `b4e2b435^`, it fails: the rerun at `big.carve` passes and keeps `b0` at 262,144 faces (`"replaced":["b0"]`). The other three face-budget tests pass both ways.
- **Every placement by name is counted:** the server's calls into `ModelStore`, counted by method, are `Define` ×2 (`define_mesh`, `primitive`), `OpenPiece` ×1 and `OpenModel` ×1 (`open`), `Clear`, `Change` ×4, `Edit`, `Restyle`, `Reshade`, `Rework`, `SetWeights`, `Weigh`, `DefineMaterial`, `DefineSkeleton`, `DefineClip`, `DeleteClip`, `Undo` and `Batch`. This matches the How line. The edit methods write `model.With(target.Name, ...)` under the target's own name only. The four `Change` callers are `delete_mesh` and `detach` (they remove a mesh or a record), `define_part` (`WithPart` leaves the mesh list alone, so an instance adds no mesh) and `keep_level` (`WithLevel` snapshots onto the part). The fourth `Change` is the run's own `WithGenerated` record write. `OpenPiece` adds only its one name: `WithPartPieceFrom` keeps the levels on the part. `GraphBakes`' `next.With` runs under `bake`, which is refused as a statement. A nested `run_script` goes through `Nested` in the same run, not `Start`, so `Placed` is not reset mid-run. The one extension (`Carve.Debug`) never touches the store.
- **Nothing else changed:** `Created` is unchanged (`defined` or new to `before`), so a whole-model `open`'s new names are still counted and a hand-made mesh a whole-model script only edits is not. The `The_face_budget_does_not_count_an_opened_hand_made_mesh_...` test passes. `Placed` is set in `Start` and cleared in its `finally` with `RunMade`, so a refused or throwing run clears it too. `Start` runs inside `Batch`, which holds `_write` for the whole run, and every statement must finish synchronously on that thread (`Invoke`). So another call's `Define` or `OpenPiece` waits for the lock and finds `Placed` null.
- **Wider run:** 104 `face_budget`, `RunScript`, `Rerun` and `Open` tests in `Carve.Server.Tests` pass at HEAD.
