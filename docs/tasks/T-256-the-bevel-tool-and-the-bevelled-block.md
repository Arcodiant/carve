---
description: >-
  bevel chamfers listed edges by a width, with its description, worked example, help entry and samples/bevelled-block.carve
---
# T-256 — The bevel tool and the bevelled block

**Status:** In Progress

**Pri:** P1

**Milestone:** M-39

**Batch:** — (standalone)

**Depends on:** T-255

**Verify:** core-unit, server-unit, scenario-replay

## Goal

An agent reaches the bevel from a plain launch: `bevel` is an MCP edit tool like `loop_cut`, taught by its description and a worked example on the agreed block. The block is committed as a sample.

## Scope

- **Server, `src/Carve.Server/BevelTool.cs`** (new): `bevel`, in the style of the other edit tools (`MeshToolSupport`: `mesh`, `verbosity`, part space, the shared report fields), with `edges` (a list of `[a, b]` vertex pairs, as `mark_edges` takes them) and `width` (metres). It calls `MeshBevel.Bevel` (T-255) and nothing else decides geometry here. It is undoable and journalled like every edit, so it is a statement of an exported script. Its answer follows the other edits: new vertices and faces, deleted, and per edge the chamfer face and any corner faces, folded at `verbosity` as `tessellate`'s lists are. Refusals are the Core's, as they stand. Register it with one added line in `CarveServer.AddTools`.
- **Description** at 3,686 characters or less (`HelpToolTests`). It covers:
  - what the bevel does;
  - every argument;
  - the rules that change a call: a vertex with 3 edges only; no vertex moves; chamfers unmapped, so finish with `project_uvs` or `unwrap`; hard edges and seams give hard or seamed rims; face values kept where the neighbours agree;
  - one worked example: the block's four edges at width 0.1.
  
  The rest (each corner case, every refusal, why chamfers are unmapped) goes in `BevelTool.Reference`, with a row in `HelpTool.Entries`, and the description ends `More: help {"tool":"bevel"} ...`.
- **Sample, `samples/bevelled-block.carve`**: the agreed block (1.0 x 0.6 x 0.6, x -0.5..0.5, y 0..0.6, z -0.3..0.3; width 0.1 on top-front, top-right, top-back and front-right vertical), with the box's six faces in six colours so a mirrored or turned view shows, and the top-front edge marked hard. Written by `CarveFile.Write` from a `define_mesh` and `bevel` made in a test, and kept equal by content to it by `BevelSampleTests` in `tests/Carve.Core.Tests`. Add a line for it in CLAUDE.md's `samples/` row.
- **Replay**: add `bevel` to `EveryToolStage.ModelChanging` with one call, so the replay scenario's tools/list check and its replay pass.
- **README**: `bevel` in the list of edit tools and one line with its worked call (run as written).
- **Tests, `tests/Carve.Server.Tests/BevelToolTests.cs`** (`unit`, on `ToolHarness`): the worked example run as written, giving the sample by content; each refusal through the tool; undo restores the mesh byte for byte; the answer's fields; and the description's length.

## Notes

- **Bound by:** T-255's rulings, as they stand. Wording that adds to a ruling, or states an outcome the person did not rule, is not allowed (M-5, M-7).
- Files owned: `BevelTool.cs`, `BevelToolTests.cs`, `BevelSampleTests.cs`, the sample, the README lines, and one added line each in `CarveServer.cs`, `HelpTool.cs`, `EveryToolStage.cs` and CLAUDE.md. A conflict that only adds keeps both sides.
- If a pinned tools/list digest or count in another test trips, name it and ask before re-taking it.
- Write down for T-257: the sample's vertex and face ids for each corner case, and the chamfer and corner faces.
- Not design-heavy. Run `finish` from inside the worktree.
