---
description: >-
  scenario-patina opens the legend and screen samples, relabels them through edit_graph and parameters, shows a missing glyph's note, and compares exports byte for byte with the samples
---
# T-389 — Labels in patina's scenario

**Status:** In Progress

**Pri:** P1

**Milestone:** M-47

**Batch:** — (standalone)

**Depends on:** T-388

**Verify:** patina-unit, scenario-patina

## Goal

The `text` node seen through patina's own tools from a plain launch. The legend and screen samples are opened,
relabelled two ways (`edit_graph`, and `parameters` on `export` and `swatch`), exported and drawn. Every export is
compared with committed PNGs, and every drawn cell is checked against exported texels.

## Scope

- **Variants**, the expected bytes for a relabel. Add `legend` with `label: "B"` and `screen` with
  `label: "TITAN"` to `tools/Patina.SampleGraphs`' variant list. They are written to `samples/graphs/legend/variants/b/`
  and `samples/graphs/screen/variants/titan/` by `GraphParameters.WithOverrides`, as `bricks/variants/grey/` is.
  `ExposedParametersTests`, or a sibling, holds them equal to the graphs.
- **`scenarios/Carve.Scenario.Patina/TextStage.cs`**, one line in `PatinaStages.cs`. It copies
  `samples/graphs/legend.texgraph`, `screen.texgraph` and `samples/fonts/` into the run folder, keeping the relative
  font path. The scenario references no product library (RV-68).
  1. **Open and export.** `open` the legend; `export` at 256; compare byte for byte with `samples/graphs/legend/`.
     Do the same for the screen at 512.
  2. **Relabel by parameters.** `export` with `parameters: {"label": "B"}` and `{"label": "TITAN"}`; compare byte
     for byte with the variants.
  3. **Relabel by edit.** `edit_graph` sets the `text` node's `text` to `"B"`, then `save` and `open`; the export
     equals the variant byte for byte, and `get_graph` shows the new text.
  4. **Seen.** `swatch` `flat` and `cube` (tiling 1) of the legend at `A` and `B`, and the screen at `SATURN` and
     `TITAN`.
     - Every flat cell and each cube face is judged from the exported texels, with `SwatchStage`'s and
       `SwatchCubeCheck.cs`'s rules, linked.
     - A cell holds a luma spread of at least 25 (M-42 lesson: a flat frame passes too easily).
     - The `A` and `B` frames differ where the glyphs differ.
  5. **A missing glyph.** `edit_graph` sets the screen's text to `"SATURN 中"`.
     - `get_graph`, `export` and `check` each give the note naming U+4E2D.
     - The export still succeeds, and `.notdef`'s ink is present right of `N`, where the layout puts it.
     - `undo` with `pop_snapshot` (push first), and the export equals the sample again.
  6. **A missing font.** The copied font renamed: `open` refuses with the fault on `font`; renamed back, it opens.
- **Breaks** made on the scenario side, each of which must fail, written to `text-breaks.txt`:
  - the expected bytes of `A` used for `B`;
  - a u-mirrored export;
  - the note's codepoint wrong;
  - the cube face judged with the label turned.
- **Size the suite.** Time the stage and the whole `base` set. If `scenario-patina` passes its 300 s guard (M-28
  lesson, T-172), give the stage a suite of its own through `PatinaStages.For` (for example
  `scenario-patina-text`) in `tests.json`, and say so under `### As built`.
- **User docs**: `guide/patina/samples.md` names the variants. `guide/patina/worked-example.md` gains a short
  relabel example only if it fits the page's story; otherwise say why not under `### As built`.

## Notes

- **Ruled by the person at planning (2026-12-20):** the samples' look was approved in T-388. This task adds no new
  look, only the same graphs relabelled. If a frame shows something the person has not seen (a cube face, for
  example), put it in front of them with the frame review.
- **Frames**: look at every frame from the verify run (`cairn test artifacts scenario-patina`), and say which you
  looked at. Plan the frame review as the second agent if the first runs long (M-6, M-7, M-21 lesson).
- **Byte-comparing checks**: the stage compares against `samples/graphs/legend/`, `screen/` and the new variants. If
  any existing comparison in scenario-patina moves, stop and ask.
- **Files**: `TextStage.cs`, `PatinaStages.cs`, the scenario's csproj (links), `tools/Patina.SampleGraphs/Program.cs`
  (the variant list), `samples/graphs/*/variants/`, the variant test, `tests.json` if a suite is added, the guide
  page and `CLAUDE.md`'s scenario-patina row. T-390 runs beside this task and touches none of these but `CLAUDE.md`, a different row; keep both
  sides.
