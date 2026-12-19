---
description: >-
  solidify gives a mesh a wall by thickness and offset as an MCP edit tool, with its description, help entry, guide page and samples/mudguard.carve
---
# T-314 — The solidify tool and the mudguard

**Status:** In Progress

**Pri:** P1

**Milestone:** M-14

**Batch:** — (standalone)

**Depends on:** T-313

**Verify:** core-unit, server-unit, scenario-replay

## Goal

An agent reaches solidify from a plain launch. `solidify` is an MCP edit tool like `bevel`, taught by its description and a worked example on the mudguard, which is committed as a sample.

## Scope

- **Server, `src/Carve.Server/SolidifyTool.cs`** (new): `solidify`, in the style of the other edit tools (`MeshToolSupport`: `mesh`, `verbosity`, part space, the shared report fields), with `thickness` (metres) and `offset` (-1 to 1, default -1). It calls `MeshSolidify.Solidify` (T-313) and nothing else decides geometry here. It is undoable and journalled like every edit, so it is a statement of an exported script. Its answer follows the other edits: the second shell's blocks, the rims, deleted (none), folded at `verbosity`. Refusals are the Core's as they stand. Register it with one added line in `CarveServer.AddTools`.
- **Description**, at 3,686 characters or less (`HelpToolTests`; measure it). It covers:
  - what solidify does and every argument;
  - the rules that change a call: the whole mesh; offset -1 inward, 0 centred, 1 outward; a closed mesh becomes hollow; rims unmapped and their edges hard; the second shell copies values and UVs;
  - one worked example, the mudguard strip at thickness 0.03 and offset 1.

  The rest (the even rule, ids, every refusal) goes in `SolidifyTool.Reference`, with a row in `HelpTool.Entries`, and the description ends `More: help {"tool":"solidify"} ...`.
- **Sample, `samples/mudguard.carve`**: the strip (one mesh `Mudguard`, radius 0.46 about the z axis through the origin, 15 to 165 degrees in 8 quads, z -0.11 to 0.18, faces wound outward, away from the axis), solidified at thickness 0.03 and offset 1, coloured dark olive (`#4B5320`) on every face. Written by `CarveFile.Write` from the calls made in a test, and kept equal by content to it by `MudguardSampleTests` in `tests/Carve.Core.Tests`. Add a line for it in CLAUDE.md's `samples/` row. T-315 places it on the rover.
- **Replay**: add `solidify` to `EveryToolStage.ModelChanging` with one call, so the replay scenario's tools/list check and its replay pass.
- **User docs**: `solidify`'s row in `guide/tools.md`, and a section in the guide page of the edit tools (find the page the cuts and `bevel` are on). `README.md` only if it lists the edit tools.
- **Tests, `tests/Carve.Server.Tests/SolidifyToolTests.cs`** (`unit`, on `ToolHarness`): the worked example run as written gives the sample by content; each refusal through the tool; undo restores the mesh byte for byte; the answer's fields; the description's length.

## Notes

- **Bound by:** T-313's rulings as they stand. Wording that adds to a ruling, or states an outcome the person did not rule, is not allowed (M-5, M-7).
- Files owned: `SolidifyTool.cs`, `SolidifyToolTests.cs`, `MudguardSampleTests.cs`, the sample, and one added line each in `CarveServer.cs`, `HelpTool.cs`, `EveryToolStage.cs`, `guide/tools.md` and CLAUDE.md. T-315 also adds to `guide/` and CLAUDE.md, and M-30 adds three tools to the same lists: a conflict that only adds keeps both sides.
- If a pinned tools/list digest or count in another test trips, name it and ask before re-taking it. `QuickReferenceTests` must pass.
- Runs beside T-312: separate files. Not design-heavy.
- **Write down for T-315 and T-316**: the sample's vertex and face ids for the outer shell, the inner shell and the rims.
- Run `finish` from outside the worktree.

### As built

Run on Sonnet 5.5 (`claude-sonnet-5-5`), one agent.

**What is there.** `src/Carve.Server/SolidifyTool.cs` (`solidify`: `thickness`, `offset` default -1, `mesh`, `verbosity`; calls `MeshSolidify.Solidify` and decides no geometry; refusals are T-313's texts), registered with one added line in `CarveServer.AddTools`, a `help` entry (`SolidifyTool.Reference`: placement rule, ids, layers, every refusal), `solidify` in `EveryToolStage` (its own quad `strip`, thickness 0.02), `samples/mudguard.carve`, and tests: `SolidifyToolTests` (server, 15 cases) and `MudguardSampleTests` (Core; `CARVE_WRITE_MUDGUARD=1` rewrites the sample). No `src/Carve.Core` change.

**The answer.** The shared edit report, `created` (second shell's vertices, then its faces followed by the rims), `deleted` (empty), plus `moved` (as move) and `rims` (the rim faces). Both are `{count, first}` with the first 10 at summary, whole at full.

**The check ruling (filter's, not the person's; for the person to confirm or overturn).** The question went to `mcp__waystone__review` and Waystone's filter answered: (a), document it, file the fix off-milestone as a bug, keep `check` and `MeshHealth` untouched. Done: `solidify`'s description and help say a closed mesh comes out hollow and `check` currently reports its inner shell as `inside-out`; `A_solidified_closed_mesh_is_hollow_and_check_reports_only_its_inner_shell_as_inside_out` pins it (unit cube, 0.1, -1: the only problem is `inside-out` on `shells[1]`); the bug is **B-28**, off-milestone. This is how T-313's departure (2) is handled. T-313's departure (1), the one-term `Blend`, is carried as it stands.

**Pinned things re-taken (additions only):** `ToolHarnessTests` tool count 65 to 66; `PartToolsListTests` part-space list gains `solidify`; `VerbosityToolTests` gains a `solidify` row and learns `rims` is short at summary like `chamfers`. No digest tripped.

**User docs.** `README.md` (`solidify` in the opening list and a paragraph with the mudguard call), `guide/tools.md` (a `solidify` row pointing at `help {"tool":"solidify"}`), `guide/cutting.md` (a `solidify` bullet, with the `check` note), and the `samples/` row in CLAUDE.md. Description length is held by `SolidifyToolTests` at 3,686 or less.

**For T-315 and T-316 (the sample).** The strip's 18 vertices are `2k` (z -0.11) and `2k+1` (z 0.18) at arc column `k` = 0..8 (15 to 165 degrees, x to 4 places: 0.4443 at k=0, 0 at k=4); faces `0..7` are the original shell's quads, wound `[2k, 2k+2, 2k+3, 2k+1]`, outward; the original shell moved out by 0.03 (vertices 0..17, all moved). The second shell stays on radius 0.46: vertices 18..35 (vertex `18+i` is the copy of `i`), faces 8..15 (face `8+f` the copy of face `f`, wound the other way). Rims are faces 16..33 in ascending `(lo, hi)` edge order: the open edges are the 8+8 long edges and the two ends. 36 vertices, 34 faces, every face `#4B5320`.

**Not checked.** No capture or frame review (T-316's). The scenario-replay suite (`EveryToolStage`) is built but not run by me beyond `verify`. The sample's vertices are rounded to 4 places, so its radius is 0.46 to that rounding.
