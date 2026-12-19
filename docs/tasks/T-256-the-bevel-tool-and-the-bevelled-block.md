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

### As built

Run on Claude Sonnet 5.5 (`claude-sonnet-5-5`), one agent.

**What is there.** `src/Carve.Server/BevelTool.cs` (`bevel`: `edges`, `width`, `mesh`, `verbosity`; calls `MeshBevel.Bevel` and decides no geometry; refusals are the Core's texts as T-255 wrote them), registered with one added line in `CarveServer.AddTools`, a `help` entry (`BevelTool.Reference`: corner cases, layers, every refusal, the worked call), `bevel` in `EveryToolStage.ModelChanging` with one call (on the replay cube after `loop_cut`), `samples/bevelled-block.carve`, and tests: `BevelToolTests` (server, 15 cases: description length and example, the example on the coloured hard-edged block giving the sample by content and one undo restoring `get_mesh` byte for byte, the answer's fields, silent and full, each refusal through the tool) and `BevelSampleTests` (Core: the sample equals `define_mesh` plus `bevel` built on the Core; `CARVE_WRITE_BEVEL=1` rewrites it). No `src/Carve.Core` change.

**The answer.** The shared edit report, plus `chamfers: [{edge:[lo,hi], face}]` (one per listed edge, ascending) and `corners: [{vertex, face}]` (one triangle per vertex where all 3 edges are listed). Both are `{count, first}` with the first 10 at summary and whole at full, as `moved` is. `created` and `deleted` are the shared fields.

**Pinned things re-taken (additions only):** `ToolHarnessTests` tool count 60 to 61; `PartToolsListTests` part-space list gains `bevel`; `VerbosityToolTests` gains a `bevel` row, and its generic comparison learns `chamfers` and `corners` are short at summary like `moved`. No digest tripped, so nothing was asked.

**User docs.** `README.md` (a paragraph with the worked call, checked against `BevelTool.Example` by a test), `guide/tools.md` (a `bevel` row pointing at `help {"tool":"bevel"}`, which `QuickReferenceTests` requires), `guide/cutting.md` (a `bevel` bullet with the call), and the `samples/` row in CLAUDE.md. Description length is held by `BevelToolTests` at 3,686 or less.

**For T-257 (the sample).** The block's corners: 0 BFL, 1 BFR, 2 TFR, 3 TFL, 4 BBL, 5 BBR, 6 TBR, 7 TBL; faces 0 front, 1 back, 2 right, 3 left, 4 top, 5 bottom (colours `#D94C3D #3D7FD9 #4CC94C #E0C03C #A04CD9 #3CC9C9`; top-front edge `[2,3]` hard, smooth shading). Bevel of `[[3,2],[2,6],[6,7],[1,2]]` at 0.1: vertices 1, 2, 3, 6, 7 deleted, 8 to 18 new, faces 0 to 5 kept and rewritten, chamfers 6 = `[1,2]` (front-right vertical), 7 = `[2,3]` (top-front, hard rim), 8 = `[2,6]` (top-right), 9 = `[6,7]` (top-back), and the corner triangle 10 at vertex 2 (TFR, the 3-edge corner). TBR (vertex 6) is the 2-edge mitre; TFL (3), TBL (7) and BFR (1) are the 1-edge ends; BFL (0), BBL (4) and BBR (5) are untouched and keep their ids. Final counts: 19 vertex slots (14 live), 11 faces.

**Not checked.** No capture or frame review (the stage is T-257's). The help entry's refusal list is the T-255 text as recorded, not re-derived from `MeshBevel.cs`. The filter's three rulings (T-255) are carried as they stand, still for the person to confirm.
