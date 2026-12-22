---
description: >-
  A material's graph slot takes parameters, {graph, output, size, parameters}, set on the graph for its bake, kept in Carve file version 16, shown by get_mesh and check with the graph's notes
---
# T-390 — Graph slot parameters in carve

**Status:** Done

**Pri:** P1

**Milestone:** M-47

**Batch:** — (standalone)

**Depends on:** T-387, T-388

**Verify:** core-unit, graphs-unit, graphs-regression, server-unit, scenario-replay, scenario-weathered, scenario-layered, scenario-planks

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

### As built

Ran on Sonnet 5.5 (claude-sonnet-5-5), one agent.

- **File version 16 taken.** Re-read on `main` and on `milestone/M-47` before starting: `LayersVersion` = 15 the highest, 16 free. `CarveFile.SlotParametersVersion`. A slot's (or a layer's graph channel's or breakup's) `parameters` object follows `size`: `{"graph": ..., "output": ..., "size": 256, "parameters": {"label": "B"}}`, names in ordinal order, written only when some graph has parameters, in which case the file is 16 (version 15's shape: layers and relationships as 15 writes them). An empty `parameters` is refused on read (it is never written). A version 15 or earlier file with the key is refused as an unknown key. Every file without parameters is written byte for byte as before (core-unit holds the samples).
- **The Core.** `MaterialGraph(Path, Output, Size, GraphSlotParameters Parameters = default)`; `GraphSlotParameters` (a struct, name-sorted, value equality, default is empty) of `GraphSlotValue`: a number, a text (a colour is its text) or a pair of whole numbers.
- **The argument's exact shape (for T-391).** `define_material`: `base_colour_texture` (any of the five slots) `{"graph": "graphs/legend.texgraph", "output": "base_colour", "size": 256, "parameters": {"label": "B"}}`; a value is a JSON number, a string, or `[w, h]` of two whole numbers; `{}` is no parameters. `define_layer`'s graph channels and `mask.breakup` take it the same way (they share `DefineMaterialTool.ParseGraph`). Each value is checked at define time through `GraphParameters.WithOverrides` on the graph as read; then the whole graph as set is validated like any slot. Errors: `base_colour_texture.parameters['label']: is 3, but must be a text of 1 to 512 characters` (the text maximum is 512, not 64 as the scope's example had), `...parameters['nope']: the graph has no such parameter; its parameters are label`, shape errors `...parameters['label']: expected a number, a text or two whole numbers [w, h], got ...`, and a text that does not fit its box is the graph's fault (T-388's ruling): `base_colour_texture.graph: the graph has faults: node 'label' parameter 'text': 13 of 28 lines fall above the box, which cannot hold them; ...`. Nothing changes on an error.
- **`render`'s `image` does not take `parameters`**: it is refused as an unknown key as today (`image.parameters: an image graph takes only graph, output and size`), `ParseGraph(..., takesParameters: false)`. Its description is at 3,637 and needs no new text.
- **The bake.** `GraphSlotBake.Load(MaterialGraph, registry)` reads the file and applies `WithOverrides` (used by `Rgba`, `Validate`, `LayerFlatten` and `LayerMaskBake`); `Key` takes the parameters (count, then name, kind and value of each), and so do `LayerFlatten`'s slot hash and `LayerMaskBake.Key`'s breakup. `GraphBakes` passes them. Two materials on one graph with different labels bake separately, each once.
- **The reports.** `define_material`'s answer and `get_mesh` give `parameters` on a slot only when it has some (`MaterialJson.Of`, layers' graph channels too); `GetMeshPartsTests`' digests are unchanged.
- **The warning wording** (T-388's notes, never a refusal): `base_colour_texture: legend.texgraph: nodes['label'].params['text']: IBMPlexSans-Bold.ttf has no glyph for U+4E2D (character 1); it is drawn as .notdef` (field, the graph's file name, `GraphNote.Message`), in `define_material`'s `warnings`, `check`'s warnings (for a mesh wearing the material) and `open`'s `material_warnings`, where each is prefixed `materials['<name>']: `. Only a slot's graph gives notes; a layer's graph channel does not (not done).
- **Description budget.** `define_material`'s graph-slot worked example and rules moved to its `Reference` (`help {"tool":"define_material"}`), where `parameters` is explained with the legend example; its description names `parameters` in the slot sentence and is shorter than before (the test holds every description at 3,686 or less; `define_layer`'s `Reference` gained a sentence). `get_mesh`, `render`, `open`, `export` and `check` descriptions are untouched.
- **Scripts.** `parameters` is journalled as given; `scenario-replay`'s `EveryToolStage` calls `define_material` once with `parameters` on a one-node `text` graph written into the run folder.
- **Tests.** core-unit `SlotParametersFileTests` (round trip, version, byte-identical without, refusals, version 15 refuses the key); graphs-unit `GraphSlotParametersTests` (the cross-process canary: legend `base_colour` at 256 and screen `glow` at 512 equal patina's committed PNGs; `label: "B"` equals the graph with B written in it; the key); server-unit `GraphSlotParametersToolTests` (a slot with parameters, saved as 16 and reopened, every refusal, two labels in one model, the warning, `help`'s entry, description lengths, a layer channel). The three breaks (key without the parameters, parameters dropped on save, overrides after the cache lookup) each fail a named test: `The_key_carries_the_parameters`, `Parameters_are_part_of_what_a_save_keeps`, `Two_labels_on_one_graph_in_one_model_are_two_bakes_each_made_once`.
- **User docs.** `guide/materials.md` ("One graph, many labels"), `guide/tools.md` (`define_material`'s and `define_layer`'s rows), `guide/patina/parameters-and-nested-graphs.md` (one line), `CLAUDE.md`'s Carve file rule and `GraphBakes` rule.
- **For M-49 ("an entry by name").** An atlas entry that names a label is one `define_material` per entry (the same graph, `parameters.label`); the bake key already separates them, so a model of many labels bakes each once. A parameter's kind is the graph's: a string for `label`, a pair `[w, h]` for an int-pair, a colour as `"#rrggbb"`. A text longer than its box is refused at define time, so an atlas builder should size the box for its longest label. A parameter is set on the graph's *exposed* name; nothing deeper is reachable.
- **Not checked.** No frame was looked at (no image opened); the baked texels are held by the canary and the key tests, not by a render. Layer graph channels' notes are not warned.
- **Since the review** (RV-194, RV-198, RV-202), the notes above read differently. `check` lists them in a separate `notes` list, and a note alone leaves `ok` true. A layer's graph channels and breakup give notes too: `define_layer` warns `layers['<name>'].<channel>: ...`, or `layers['<name>'].mask.breakup: ...` for the breakup. `open` and `check` prefix every note `materials['<name>'].`, and the position reads `(at codepoint N of the text)`. A text's limit is worded in UTF-16 code units.
- **Version 17, not 16.** At the rebase onto `main`, after M-44 took Carve file version 16 for LODs, slot parameters became version 17 (version 16 + parameters), by the person's ruling.
