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
