---
description: >-
  pack_uvs packs the islands of several meshes into one shared UV tile (size, gutter, density, share, rotate) in one undo step, refusing unmapped faces and fractional uv_offsets and changing nothing on a failure
---
# T-352 — The pack_uvs tool

**Status:** In Progress

**Pri:** P1

**Milestone:** M-44

**Batch:** — (standalone)

**Depends on:** T-349

**Verify:** core-unit, server-unit, scenario-replay

## Goal

An agent calls `pack_uvs` from an ordinary MCP client and gets several meshes' islands in one shared tile at even
texel density, with a report. A failed call leaves every UV as it was, and a successful one is one `undo`.

## Scope

- **Tool** `src/Carve.Server/PackUvsTool.cs`, registered in `CarveServer.AddTools` after `project_uvs`:
  `pack_uvs {meshes, size?, gutter?, into?, density?, rotate?, share?, verbosity?}`.
  - `meshes` is a list of mesh or part names. A part resolves to the mesh it shows, and an instance to its owner's
    mesh. Each mesh is packed once, so instances share by construction.
  - `share` is `[[{"mesh":"deck","face":12},{"mesh":"deck","face":40}], ...]`. `density` is `"even"`, `"keep"` or a
    number in texels per metre.
- **Atomic over meshes**: one `ModelStore.Change` that swaps every packed mesh and clears each one's tiling mark. That
  is one journal entry and one undo step, and a refusal changes nothing.
- **Fractional `uv_offset` refused**: any part showing a packed mesh with a `uv_offset` whose u or v is not a whole
  number is refused by name (`parts['door_b'].uv_offset: [0.5, 0] would sample other islands of the shared tile; use
  whole units or none`). A whole-unit offset is allowed.
- **Result** JSON:
  - `{meshes, islands, occupancy, density (texels per metre), size, gutter}`;
  - `shared`: each group's islands as `{mesh, lowest_face}`;
  - `input_overlaps`: accidental overlaps found in the input, now separated, as `{a: {mesh, lowest_face}, b: {...}}`;
  - `not_fitted` (with a fixed density, and the call refused);
  - `largest`: the five largest islands with `rect` and `turned`;
  - verbosity `full` adds `all`, and `silent` answers `{ok: true}`.
- **Description** under 3,686 characters, held by `HelpToolTests`: what it does, every argument, the rules that change
  a call, one worked example run as written by a test, ending `More: help {"tool":"pack_uvs"} gives ...`. A
  `Reference` with the result fields in full and a `HelpTool.Entries` row. Keep the example's names neutral (no
  "terminal", "housing", "cassette"), since T-355's round must not be led.
- **Script and replay**: `pack_uvs` is a statement of the exported script, like every model-changing tool. Add it to
  `EveryToolStage.ModelChanging` and call it there on two of the stage's meshes (scenario-replay). A saved script
  replays byte for byte.
- **Docs**: a `pack_uvs` section in `guide/uvs.md`. It covers when to use `pack_uvs` and when `unwrap`, the sharing,
  that instances share by construction, that `check` still warns of an intended overlap inside one mesh, and that a
  fractional `uv_offset` set after a pack is not warned of. Also a row in `guide/tools.md`.
- **Tests** in `tests/Carve.Server.Tests` (`ToolHarness`, unit):
  - each refusal;
  - undo restores every mesh;
  - a part name and an instance resolve to one mesh;
  - tiling is cleared, so `bake` accepts;
  - the worked example;
  - the counts in `ToolHarnessTests` and `VerbosityToolTests` rows.

## Notes

- Decided at M-44's planning (2026-12-18), by the person: a new tool, not a mode of `unwrap`; share groups by
  `{mesh, face}`; density even by default with `keep` and a number; a fractional `uv_offset` refused and a whole one
  allowed; no `check` warning for a fractional offset; unmapped faces refused; tiling meshes accepted and cleared.
- Sonnet, one agent, possibly a continuation. T-349's As built gives the Core result fields and refusal texts. Quote
  them; do not re-word them in the server.
- Pins this will likely trip: the tool count in `ToolHarnessTests`, the `tools/list` digest tests,
  `QuickReferenceTests` (a row in `guide/tools.md` and a help pointer), and `EveryToolStage`'s completeness check.
  Each only gains this tool. Ask before re-taking any digest that moves for another reason.
- Shared files: `CarveServer.AddTools`, `HelpTool.Entries`, `guide/uvs.md` and `guide/tools.md` (with T-350 and
  T-351). Only add, and keep both sides in a conflict.
- The milestone's own `unwrap`, `project_uvs` and `get_mesh` descriptions are at their caps (3,674, 3,682 and 3,684).
  Do not add to them. Point from `guide/uvs.md` instead.
