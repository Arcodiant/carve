---
description: >-
  pack_uvs packs the islands of several meshes into one shared UV tile (size, gutter, density, share, rotate) in one undo step, refusing unmapped faces and fractional uv_offsets and changing nothing on a failure
---
# T-352 — The pack_uvs tool

**Status:** Done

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

### As built

Built by one agent on Sonnet 5.5. `src/Carve.Server/PackUvsTool.cs` (registered after `project_uvs`; `HelpTool.Entries` row; `Reference`),
tests `tests/Carve.Server.Tests/PackUvsToolTests.cs` plus a `pack_uvs` row in `VerbosityToolTests` (which now skips `all`) and the
tool count 69 in `ToolHarnessTests`; `EveryToolStage.ModelChanging` and a call on `plate` and `flat` (size 256, gutter 2); docs: a
`pack_uvs` section in `guide/uvs.md`, a row in `guide/tools.md`. One Core addition: `UvPackIsland.Group` (index of the island's share
group, -1 none; trailing, defaulted), so the tool can list `shared`. The description is under the cap (held by `HelpToolTests`).

Review fixes (RV-185): the refusal header counts the real problems (not the `and N more` line or the `not_fitted` data line); the
description says `size` is texels across the whole unit square and `into` the part of it used; `largest` is ranked by bounding-rectangle
area; the tool's own argument refusals, `rotate: false`, `into` and a share entry named by a part or instance are tested.

**Arguments** `{meshes (required), size?, gutter?, into?, density? ("even"|"keep"|number), rotate?, share?, verbosity?}`; `size` and `gutter`
must be whole numbers; Core's ranges and refusals are passed through word for word as `Element: Message`.

**Result JSON** (success; no `not_fitted`, `mesh` names are the meshes packed, an instance or part resolved to its mesh, each once):

```
{"meshes":["a","b"],"islands":12,"occupancy":0.41,"density":512.3,"size":512,"gutter":2,
 "shared":[[{"mesh":"a","lowest_face":0},{"mesh":"b","lowest_face":0}]],
 "input_overlaps":[{"a":{"mesh":"a","lowest_face":1},"b":{"mesh":"b","lowest_face":1}}],
 "largest":[{"mesh":"a","lowest_face":4,"faces":1,"rect":[u0,v0,u1,v1],"turned":false,"density":512.3}, ...5],
 "all":[...every island in the form of largest, verbosity full only]}
```
`largest` is by UV rect area, ties by island order. `silent` answers `{"ok":true}`. `shared` is one array per group in share order (`[]` when none).

**Refusals** are a tool error `pack_uvs failed with N problem(s); the current mesh is unchanged:` then one line each:
- `meshes['zz']: no mesh or part with geometry named 'zz'; the model's meshes are a, b` (an empty part is the same)
- `parts['door_b'].uv_offset: [0.5, 0] would sample other islands of the shared tile; use whole units or none` (any part showing a packed mesh, instance or own)
- every Core refusal as in T-349's As built (`meshes['deck'].faces[7]: no UVs; unwrap or project_uvs first`, `size: ...`, `density: ...`, `share[...]...`)
- argument shape: `meshes: required but missing`, `size: expected a whole number, got ...`, `rotate: expected true or false, got ...`,
  `density: ... is not a density; it must be 'even', 'keep' or a finite number of texels per metre greater than 0`,
  `share[0][1]: expected {"mesh": a name, "face": a face id}, got ...`
- a fixed density that does not fit: Core's `density: 1 of 3 islands cannot be placed at 600 texels per metre, size 1024 and a gutter of 4; the largest density that fits is 506`
  and a second line `not_fitted: [{"mesh":"a","lowest_face":0},...]` (first 20, then ` and N more`)
- more than 20 problems (a wholly unmapped mesh): the first 20, then `and N more problem(s) not listed`.
Share mesh names may be part names (resolved as `meshes` are). Unmapped meshes, unknown meshes and offsets are all reported in the one call
only as far as each check goes: an unknown mesh or fractional offset stops before Core runs (so Core's face errors come in a later call).

**Checked**: the unit suites above and `cairn task T-352 verify` (core-unit, server-unit, scenario-replay, replays byte for byte). Not
checked: a scratch run on the samples (T-349 did one for Core), `render`'s uvs look of a packed result (T-351), a fresh agent's use (T-355).
Two cubes box-projected into one square overlap each other, so the worked example's result lists 5 `input_overlaps`, as the test shows.
