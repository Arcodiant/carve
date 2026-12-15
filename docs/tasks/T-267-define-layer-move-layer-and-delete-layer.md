---
description: >-
  Three new carve tools add or replace, reorder and remove a material's layers, each one undo step and one script statement, with worked examples on the layered crate
---
# T-267 — define_layer, move_layer and delete_layer

**Status:** In Progress

**Pri:** P1

**Milestone:** M-30

**Batch:** — (standalone)

**Depends on:** T-265

**Verify:** server-unit, scenario-replay

## Goal

Three new carve tools change a material's stack: `define_layer` adds a layer or replaces one by name, `move_layer`
reorders, and `delete_layer` removes. Each is one undo step and one statement of a saved script.

## Scope

- **`define_layer`** `{material, name, index?, base_colour?, metallic?, roughness?, emissive?, occlusion?, normal?,
  mode?, opacity?, mask}`, as agreed (M-30's file):
  - A channel is a flat value (`#RRGGBB` or 0 to 1) or `{graph, output, size}`, as `define_material`'s slots are;
    `normal` is a graph output only.
  - `mask` is `{faces: {<mesh>: [ids]} | group | material, map?, breakup?}`, at least one term.
  - A name that exists is replaced whole, in its place unless `index` is given; a new one goes on top unless `index`
    is given. 0 is just over the base.
  - It answers `{replaced, layer, layers:[names in order], warnings}`.
  - It warns, as `set_material` does, for each mesh wearing the material that cannot feed the mask: no UVs, a group
    or material it lacks, overlapping UVs.
- **`move_layer`** `{material, name, index}` and **`delete_layer`** `{material, name}` each answer the new order.
- **Errors**: each names its argument and changes nothing, and each has one test:
  - an unknown material or layer (the names are listed);
  - a bad name, mode or opacity;
  - a channel the slot rules refuse (as `GraphSlotBake.Validate` refuses it);
  - a mask with no term, or with two of faces, group and material;
  - an unknown mesh or face id;
  - an index out of range.
- **Scripts**: register each tool through `MeshToolSupport.Create` with its file reads declared (`base_colour.graph`,
  `mask.breakup.graph` and so on). These are object properties, which `JournalCall.Find` already walks. Add all
  three to `ModelChanging` in `scenarios/Carve.Scenario.Replay/EveryToolStage.cs` and call each there, so A and B
  stay equal byte for byte. Do not add them to `RunScriptTool.Refused`.
- **Text**: each description has what it does, every argument, and one worked example on the layered crate (the
  paint layer of T-265's sample), held under the cut by `HelpToolTests`. The rest goes in `define_layer`'s
  `Reference` and a `HelpTool.Entries` row. `define_material`'s and `set_material`'s descriptions are not lengthened.
- **Tests** (`unit`, `ToolHarness`): every worked example as written; each refusal; each one undo step; the round trip
  through `save_script` and `run_script`.
- **README**: the three tools and the layer shape.

## Notes

- Read M-30's **Decided at planning (2026-12-01)** in `docs/milestones/M-30-layered-materials.md` first: every
  decision there binds this task. A rule it does not settle, or a check this task would loosen, goes back to the
  person rather than landing (CLAUDE.md, *Ask, don't land*).
- Re-measure every tool description this task touches against the 3,686 cut (`HelpToolTests`): `define_material`
  and `render` are within about 100 characters of it today, so new text goes to the tool's `Reference` (`help`).
- The tool shape and the three names are the person's (2026-12-01). An argument the agreed shape does not hold goes
  back to the person.
- It renders and evaluates nothing (T-268 and T-269 do). A graph is validated as `define_material` validates a slot.
- Runs beside T-266 and owns the new `LayerTools.cs`, `Program`'s tool registration line, `HelpTool.Entries` and
  `EveryToolStage.cs`. `README.md` is shared with T-266: keep both sides.
- It changes the tool list, which `scenario-replay` reads, so that suite is on its **Verify** line.
