---
description: >-
  A new tool delete_mesh removes one whole mesh by name, so an agent can drop a hand-made old attempt before a script makes that name
---
# T-261 — A tool removes a whole mesh

**Status:** In Progress

**Pri:** P1

**Milestone:** M-35

**Batch:** — (standalone)

**Depends on:** T-247

**Verify:** core-unit, server-unit, scenario-replay

**Perf:** skip: Carve declares no heavy suites

## Goal

An agent can remove a whole mesh through carve's own tools. Today nothing does: `delete` takes vertices and faces and keeps at least one face. So a hand-made mesh whose name a script needs (M-35's planted `post_3`) can only be got rid of by editing the Carve file by hand or by `clear()`. Added before T-250 by the person's ruling (2026-11-29, "Add a remove-mesh tool first").

## Scope

- **A new tool `delete_mesh {mesh}`** that removes the named mesh and nothing else. It is one undo step; `undo` puts the mesh back as it was.
- **Refusals**, each a tool error that changes nothing:
  - an unknown mesh name;
  - a mesh a part uses, as an instance or a child: name the part. This matches the person's ruling on a rerun that would remove such a mesh (T-247);
  - inside `run_script`, a mesh the run may not change, by T-247's ownership rule, with the same message form. Called directly, outside a run, it may remove any mesh, hand-made or generated.
- **The record:** removing a generated mesh drops it from its run's entry in `generated`, and an entry left empty is dropped, as T-247 does.
- **The journal:** `delete_mesh` is journalled, so it is a statement of the exported script. It joins scenario-replay's `EveryToolStage` `ModelChanging` list and its every-tool session.
- **The description** stays at 3,686 characters or fewer, with one worked example. The tool count pin goes from 49 to 50. The README names the tool, and the `scripts` help topic says how to clear a hand-made mesh out of a script's way.
- **T-249's round:** the note for T-250 in T-249's `### As built` says no tool removes a mesh. Add a line in this task's `### As built` that `delete_mesh` now does, for T-250 to read. Do not change the briefs, `start.carve` or the checks.

## Notes

- Make the strictest choice where this does not settle a rule, list each one in `### As built`, and ask the person about any that would change a check.

### As built

Run on Sonnet 5.5.

- `src/Carve.Server/DeleteMeshTool.cs`: `delete_mesh {mesh}`, registered after `detach`. One `store.Change` step (so one undo step, journalled like every tool). Refuses, changing nothing: an unknown name (lists the meshes), a mesh another part uses as `instance_of` or `parent` (names the part). Removes the mesh through `Model.WithoutMeshes` (which also drops a part of the same name) and drops it from `generated`, an emptied run entry with it.
- Inside `run_script` no new code: T-247's per-statement ownership comparison sees the mesh gone and refuses with `line N: delete_mesh: 'x' was made by hand, not by this script`; a mesh the script made itself may be removed and is then not recorded.
- Description 3,686 or fewer (HelpToolTests passes), one worked example; the tool pin is 50. `delete_mesh` joins `EveryToolStage.ModelChanging` and the every-tool session (a scratch quad made then removed, after `detach`), and `VerbosityToolTests`. Test: `RerunToolTests.Delete_mesh_removes_one_mesh_...`.
- README: one sentence in the reruns paragraph naming `delete_mesh`. `help scripts` (`ScriptsTopic.cs`) says to call it before the run to clear a hand-made mesh out of a script's way.
- Strict choices the spec left open: a part with the mesh's own name is removed with it, and a part pointing at it blocks it even when called directly (no override).
- **For T-250:** T-249's note that no tool removes a mesh is out of date: `delete_mesh` now does, so a hand-made `post_3` can be cleared with it. The briefs, `start.carve` and the checks are unchanged.
