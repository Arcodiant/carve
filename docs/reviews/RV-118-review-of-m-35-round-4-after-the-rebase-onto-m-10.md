---
description: >-
  Review of M-35 round 4, after the rebase onto M-10
---
# RV-118 — Review of M-35 round 4, after the rebase onto M-10

**Status:** Answered

**Reviews:** M-35

**Round:** 4

**Previous:** RV-117

**Diff:** 1fe58d2183afccfa900f899af3de7dc0494f6c94 against origin/main

**Reviewer:** one fresh reviewer, claude-opus-5-5, checking the rebase onto M-10

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### F1 — A rerun that rebuilds its meshes with `primitive` is not held to the face budget

**Where:** `src/Carve.Server/RunScriptTool.cs:421`

**Rubric:** correctness (a ruled budget, D-8 *Budgets*: 250,000 faces "of the meshes the run created")

**Severity:** Major

`Created` (line 354) counts a mesh whose name was absent before the run, or one in `defined`, and only a `define_mesh` statement adds to `defined` (line 421). `primitive`, M-10's other way to make a mesh, replaces a mesh under an existing name the same way (`store.Define`, `PrimitiveTool.cs:111`) but is left out. So on a rerun every mesh the script rebuilds with `primitive` counts as not created, and so do the faces later edits add to it. Scratch probe against the branch's build (`carve.exe` copied out of `src/Carve.Server/bin/Debug`, over stdio): `p.carvescript` is `param n = 2`, then `for i in 0..n { primitive(kind: "box", name: "b" + str(i)); subdivide levels 3, 3, 1 }`, 98,304 faces a mesh. `run_script` at n 2 passes. The rerun at n 3 also passes, keeping 294,912 faces with `replaced: ["b0","b1"]`. The same script run fresh at n 3 is refused at line 6 for the budget. So is the `define_mesh` version of the rerun (`d.carvescript`, n 2 then 3). Each rerun can add more under the budget, so the limit grows without bound. Fix: add the mesh to `defined` for `primitive` as for `define_mesh` (or for any statement that replaces a mesh's object under a name it gives). Then add a rerun case with `primitive` to `The_face_budget_counts_the_runs_own_meshes_and_passing_it_keeps_nothing`.

**Outcome:** fixed

How: `RunScriptTool` now adds the meshes a `primitive` statement made or replaced to `defined`, as `define_mesh` did (they are the only two tools that place a mesh by name, through `ModelStore.Define`; the rest edit or remove), so a mesh the run made stays counted through later edits and a rerun is held to the budget; a hand-made mesh a script only edits after an `open` is still not counted (the run did not create it). Tests: `The_face_budget_counts_the_meshes_a_rerun_rebuilds_with_primitive` (failed before, passes after) and `The_face_budget_does_not_count_an_opened_hand_made_mesh_a_whole_model_script_only_edits` (failed on the first, broader fix, passes on this), in `RunScriptLanguageTests.cs`.

## Summary

Checked on `082a8d91` (merge base `3272f316`, release 0.23.0).

1. **The conflict resolutions.** `git diff origin/main...HEAD` on the five paths shows only M-35's additions. `CarveServer.cs` keeps M-10's `primitive`, `rotate`, `scale` and `mirror` and adds `detach` and `delete_mesh`: 52 tools plus `render` and `render_glb`, which makes the 54 pinned in `ToolHarnessTests.cs`. `tools/list` on the built server returns 54. `Carve.slnx` and `tests.json` add the stairs scenario, the model-script suite and their inputs, and M-10's `scenario-shapes` and `ShapesAcceptance` entries are untouched. `CLAUDE.md`'s `samples/` row keeps M-10's `wheel.carve`/`barrel-turned.carve` clause (compared with merge `2a5ec9ff`'s side) and adds the stairs samples.
2. **M-10's tools against M-35's rules.** Ownership is a mesh-by-mesh compare (`Own`, not per tool). So `rotate`, `scale` and `mirror` on a mesh the script did not make are refused, and so is `primitive` over one. A mesh `primitive` makes falls into `Made` through the new-name loop, so it is recorded as the script's. The face budget misses `primitive` on a rerun (F1, probed). Named results are made at `full` for every tool whose schema has `verbosity`, which all four have. `EveryToolStage` lists all four as statements, and the replay stage runs them from the exported script. `save_script`'s closing `detach` comes from the model's record and does not depend on the tool. The `scripts` topic names what it journals by class ("define_mesh, every edit, ... the rest that change the model"), so it lists none of the four by name. The README verbosity list keeps M-10's tools.
3. **Docs against `main`.** D-8's mirror and generator lines agree with M-10 (the mirror-in-placement question is still left to M-36). I found nothing in README or `help {"topic":"scripts"}` (read from the running server) that contradicts M-10. The longest tool description is 3,684 characters (`define_mesh`, `get_mesh`), within 3,686.

I did not re-run the 35 suites. I did not re-review M-35's code away from where it meets M-10.
