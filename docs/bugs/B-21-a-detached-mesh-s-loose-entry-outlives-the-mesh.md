---
description: >-
  RunScriptTool keeps a detached mesh's loose entry for the whole run, so a caller of the detaching script may change a same-name mesh another script makes later, and a refusal may name a stale owner
---
# B-21 — A detached mesh's loose entry outlives the mesh

**Status:** Open

**Severity:** Minor

**Milestone:** — (off-milestone)

Found by RV-117 F1 and F2 (round 3 of M-35's review); filed off-milestone by Waystone's filter's answer, 2026-11-30, for the person to confirm or overturn.

## Symptom

1. **Ownership (RV-117 F1, Minor).** Inside one run, a caller of a script that detached another script's mesh may change a mesh made later under the same name by a script it never ran. A probe on `ToolHarness` at `ccadb399` ran `o.carvescript`: `run_script(path: "s.carvescript")` (defines `step3`), `run_script(path: "a.carvescript")` (with `go` 0 it runs `other.carvescript`, which is `detach(meshes: ["step3"])`), `delete_mesh(mesh: "step3")`, `run_script(path: "z.carvescript")` (defines `step3` again), `run_script(path: "a.carvescript", params: {"go": 1})` (with `go` 1 it moves `step3`). The run succeeds; the moved `step3` is kept and still recorded as `z.carvescript`'s at z's hash. Without the earlier detach the same move is refused: `move: 'step3' was made by z.carvescript, not by this script`.
2. **Owner text (RV-117 F2, Nit).** A refusal can name the owner kept at the detach rather than the current one, including the refused script itself when it reruns inside one run (at session level the same rerun correctly says "made by hand").

## Cause

`src/Carve.Server/RunScriptTool.cs`: `loose[name]` (added for RV-116 F1) is set once at the detach and never dropped; `Own` and `Mine` read it before any other rule, and `Owner` reads it first.

## Fix

Drop a name's `loose` entry when its mesh is removed or made again, where `Own` already updates `Made`, and have `Owner` name the current owner. Test the probe's case and the rerun's refusal text.

## Verified by
