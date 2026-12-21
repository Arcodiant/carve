---
description: >-
  A material's graph slot takes parameters, {graph, output, size, parameters}, set on the graph for its bake, kept in Carve file version 16, shown by get_mesh and check with the graph's notes
---
# T-390 — Graph slot parameters in carve

**Status:** In Progress

**Pri:** P1

**Milestone:** M-47

**Batch:** — (standalone)

**Depends on:** T-387, T-388

**Verify:** core-unit, graphs-unit, server-unit, scenario-replay, scenario-weathered, scenario-layered, scenario-planks

## Goal

One graph can label many surfaces. A material's graph slot can set the graph's exposed parameters,
`{"graph": "legend.texgraph", "output": "base_colour", "parameters": {"label": "B"}}`, and its bake, render and
export follow them. Changing a label is one `define_material` call through MCP (the person's ruling).

## Scope

- **The Core.** `MaterialGraph` (`src/Carve.Core/Material.cs`) gains `Parameters`, sorted by name, empty by default.
  - `Carve.Core` references nothing, so it cannot hold Patina's `ParamValue`. Give it a small value type of its own:
    a number, a string, or a pair of whole numbers. A colour is a string, as the file writes it.
  - Slot equality and hashing include the parameters.
- **The file: Carve file version 16**, a slot's `parameters` object after `size`.
  - It is written only when a slot has parameters, so every existing file stays byte-identical.
  - **Re-read the free version on `main` before starting.** It was 16 at planning (2026-12-20, `LayersVersion` = 15
    the highest), but planned tasks in other milestones name versions too (T-327, T-360).
  - Update `CLAUDE.md`'s Carve file rule with the version and what it adds.
- **The tools.** `define_material`'s slots and `define_layer`'s graph channels (they share `MaterialTools.ParseGraph`)
  take `parameters`.
  - Each value is checked at define time through `GraphParameters.WithOverrides` (T-387) on the graph as read.
  - An error names the argument: `base_colour_texture.parameters['label']: is 3, but must be a text of 1 to 64
    characters`, and the parameters the graph has.
  - Nothing changes on an error.
  - `render`'s `image` `{graph, output, size}` (it shares the parser): take `parameters` there too, if it needs no
    description text. Otherwise refuse it as an unknown key, as today, and say which under `### As built`.
- **The bake.** `GraphSlotBake` applies the overrides before evaluating.
  - `GraphSlotBake.Key` and `GraphBakes` key on the parameters. M-29 lesson: the key once left out the slot.
  - Two materials on one graph with different labels bake differently in one render, and each is baked once.
  - The layer flatten (`LayerFlatten`, `LayerMaskBake`) passes a channel's parameters the same way.
- **The reports.**
  - `get_mesh` and `define_material`'s answer list a slot's `parameters` only when it has some. A slot without them
    reads exactly as today, so `GetMeshPartsTests`' digests hold. If one moves, stop and ask.
  - **The graph's notes (T-388)** become warnings: `define_material`'s and `open`'s warnings, and `check`'s, worded
    `base_colour_texture: legend.texgraph: <the note>`, as `GraphSlotProblem` words a slot's problems. A note never
    refuses.
- **Description budget.** `define_material` was 3,678 of 3,686 at planning (2026-12-20). Move its graph-slot text
  (the worked example of graph slots, or the slot rules) into its `Reference`, served by
  `help {"tool":"define_material"}`, and add `parameters` there. The description gains at most a clause. Re-measure
  every description you touch: `get_mesh` 3,684, `render` 3,637, `open` 3,519, `export` 3,473, `check` 2,623.
- **Scripts.** `define_material` is journalled. `save_script` writes `parameters` as given, and a script run from
  `clear` gives the same file (D-8). `scenario-replay`'s `EveryToolStage` calls `define_material` once with
  `parameters`, on a small graph with a string parameter written into the run folder.
- **Tests**:
  - **Core** (`core-unit`): version 16 round trip bit-exact, a file without parameters written byte-identical to
    version 15, and every committed sample unchanged.
  - **Carve.Graphs** (`graphs-unit`): the **cross-process canary**. Carve's bake of
    `samples/graphs/legend.texgraph`'s `base_colour` at 256 equals patina's committed `samples/graphs/legend/` PNG
    texel for texel, and the same for `screen`'s `glow` at 512: "the same pixels in patina and in Carve" (M-47's
    file). With `label: "B"`, the bake equals `WithOverrides` evaluated in the test.
  - **Server** (`server-unit`, `ToolHarness`):
    - a slot with `parameters`;
    - every refusal;
    - two labels on one graph in one model;
    - the warnings for a missing glyph;
    - the reports with and without parameters;
    - `help`'s entry;
    - each description's length.
  - **Breaks**, each of which must fail: the key without the parameters, the parameters dropped on save, and the
    overrides applied after the bake's cache lookup.
- **User docs**:
  - `guide/materials.md`: slot parameters, with the legend relabelled as the example;
  - `guide/tools.md`: `define_material`'s and `define_layer`'s rows (the `help` pointer);
  - `guide/patina/parameters-and-nested-graphs.md`: one line pointing to carve's use.

## Notes

- **Ruled by the person at planning (2026-12-20):** slot parameters in carve, stored in the Carve file, rather than a
  graph file per label. M-49's atlas will build on this. Note under `### As built` anything here that M-49's "an
  entry by name" will need.
- **This task decides a file format and a tool argument.** It is design-heavy: give it Opus. Expect two agents.
- **Byte-comparing checks.** Each of these must stay as it is:
  - `samples/barrel-weathered.carve`, `crate-layered.carve` and `barrel-planks.carve`, compared by their scenarios
    and load tests (its `**Verify:**`);
  - `GetMeshPartsTests`' digests;
  - `scenario-replay`'s A and B saves.
  - If any moves, stop and ask; do not re-take.
- **Write under `### As built`, for T-391:**
  - the argument's exact shape;
  - the warning wording;
  - the file version taken;
  - whether `render`'s `image` takes parameters.
- **Files**: `Material.cs`, `CarveFile.cs`, `MaterialTools.cs`, `LayerTools.cs`, `GraphSlotBake.cs`,
  `GraphBakes.cs`, `GraphSlotProblem.cs`, `CheckTool.cs`, `OpenTool.cs` (warnings), `LayerFlatten.cs` and
  `LayerMaskBake.cs` if channels carry them, `HelpTool` entries, `EveryToolStage.cs`, the tests, the guide pages and
  `CLAUDE.md`'s file rule.
  - T-389 runs beside this task and touches none of these but `CLAUDE.md` (a different row). Keep both sides.
