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

### As built

Built by Claude Sonnet (claude-sonnet-5-5).

- **Tools** (`src/Carve.Server/LayerTools.cs`): `define_layer`, `move_layer`, `delete_layer`, registered in `CarveServer.AddTools` (the registration line, not `Program.cs`), each one `ModelStore.Change` through T-265's `Model.WithLayer`, `WithLayerMoved` and `WithoutLayer`. Replies: `{replaced, layer, layers, warnings}` for define, `{layer, layers}` for move and delete. The mask is written as agreed: `faces: {<mesh>: [ids]}` (replaces every mesh's ids for the layer), `group`, `material` (one of the three), `map: {occlusion:{rays, reach} | curvature:{width}, range:[lo,hi], invert}`, `breakup: {graph, output, size}`. `map` needs `range` and its parameters (no defaults were agreed).
- **Journal**: `define_layer` declares `base_colour.graph`, `metallic.graph`, `roughness.graph`, `emissive.graph`, `occlusion.graph`, `normal.graph`, `mask.breakup.graph`. `SaveScriptTool.Replace` rewrote only a path one level down (`name.property`), so `mask.breakup.graph` would have been written over `mask.breakup` whole; it now walks the whole path. The round trip through `save_script` and `run_script` is tested.
- **Graph checks** are `GraphSlotBake.Validate` as `define_material` does, by the slot that packs alike: `base_colour` as the base colour slot, `emissive`, `normal` and `occlusion` as theirs; `metallic`, `roughness` and the mask `breakup` as the occlusion slot (a grey output). The spec does not say which slot a layer's `metallic`/`roughness` graph is held to, so this is a choice for the person to confirm. Errors read `<argument>.output` or `<argument>.graph`.
- **Warnings**: per mesh wearing the material, a `group` or `material` mask term it lacks, and a UV layout that fails (`MeshBakeSource.Layout` at the largest graph size in the layer, else 1024: no UVs, overlapping UVs). The layer is stored all the same.
- **Face masks of kept levels**: not rewritten by the layer edits; decided not to, because the writer already leaves out a stale level mask and no scope change is needed. One edge: a level's stale mask for a deleted layer would come back if a layer of the same name is defined again (a part's level is not a model mesh, so `WithLayer` does not see it). Not tested; noted for the person.
- **Text**: `define_layer` has what it does, every argument, and the worked example (the crate's paint on eight planks, run as written on `samples/crate-layered.carve`); its `Reference` and a `HelpTool.Entries` row hold the map term, breakup, faces rule and graph rules. Lengths of the descriptions against the 3,686 cut: `define_layer` about 1,900, `move_layer` about 570, `delete_layer` about 450 (`HelpToolTests` holds the limit). `define_material`'s and `set_material`'s descriptions are unchanged.
- **Tests**: `LayerToolTests` (30: the three examples as written, add/replace/move/delete each one undo step, 26 refusals each naming its argument and changing nothing, the warnings, the script round trip); rows added to `VerbosityToolTests`, the reads list in `JournalToolTests`, and the tool count (63) in `ToolHarnessTests`. `EveryToolStage` calls all three and lists them in `ModelChanging`.
- **Docs changed**: `README.md` (a paragraph on layers), `guide/materials.md` (a Layers section), `guide/tools.md` (three rows). The guide says layers are stored and read back and not yet drawn (T-268).
- **Not checked**: no frames (the member renders nothing); a graph channel's `size` clamping beyond what `ParseGraph` does; `define_layer` with a `mesh` that is a part's level.
