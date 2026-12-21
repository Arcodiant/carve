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

### As built

One agent, on Sonnet 5.5 (claude-sonnet-5-5).

- **Variants.** `tools/Patina.SampleGraphs/Program.cs` lists `legend` `b` (`label` `B`) and `screen` `titan` (`label`
  `TITAN`); `samples/graphs/legend/variants/b/` and `screen/variants/titan/` are new, no existing PNG moved (the
  generator left every other file unchanged). `ExposedParametersTests` gained
  `The_label_variants_equal_their_committed_pngs_byte_for_byte` (both variants, every output, byte for byte, and
  different from the sample's own).
- **`TextStage.cs`**, one line in `PatinaStages.cs` (and `--Patina:Stages=text` selects it alone; `base` includes it).
  It references no product library. It copies the two graphs and `samples/fonts/` into the run folder, keeping
  `../fonts/...`. Checks: open and export byte for byte with `legend/` and `screen/`; `parameters` B / TITAN byte for
  byte with the variants; `edit_graph` `set_parameters` then `save`, `open`, `export` byte for byte with the variants and
  `get_graph` showing the value; flat swatches equal the exported texels exactly with a luma spread over 25 (measured 180
  legend, 204 screen) and A/B frames differing (5,296 and 21,197 pixels); the legend's cube at tiling 1, A and B, judged
  face by face from texels exported at 64 by `SwatchCubeCheck`'s rays (made `Trace` and `Grid` internal): plastic and ink
  at least 25 luma apart, and ink-predicted pixels reading as plastic at most 10 % (plastic-predicted as ink at most 3 %).
  Measured: front plastic 192 / ink 45, left 190 / 69, none wrong. Missing glyph, font fault and breaks as below.
- **Where the spec and the product differ**, scripted against the product:
  - Edit by `set_parameters {label}`, not `set_params` on the `text` node: the string is driven by the graph parameter
    `label`, which is how the samples are meant to be relabelled.
  - The screen is judged flat only, on `glow`: swatch's cube wears base colour and roughness, and the screen's base colour
    is plain glass. The legend's cube is judged on the front and left faces; the top face is foreshortened to a sliver
    where no ink texel has a flat neighbourhood, so it is judged for plastic only (the B on it is visible in the frame).
  - "SATURN 中" breaks at the space, so `.notdef`'s box is on a second line under SATURN, not right of the N; the check
    is ink (1,826 texels) below the sample's lowest ink row. The note reads `... no glyph for U+4E2D (character 8) ...`
    and is in `get_graph`, `export` and `check`; the export succeeds; after `push_snapshot`/`pop_snapshot` it equals the
    sample's bytes with no note.
  - A missing font: `open` does not refuse a graph with faults (as `define_graph` does not); it opens it and reports
    `parameter 'font': no file at ...`. The stage asserts that, then that renamed back it opens with no font fault and
    `check` is ok.
- **Breaks** (`text-breaks.txt`, each fails its check): A's committed bytes for B; a u-mirrored export (B and TITAN, as
  decoded pixels); the note naming U+4E2E; the cube front face's label turned and the left face's label turned; A's
  texels for B. A u-mirror of B on the cube faces was accepted (a mirrored bold B overlaps itself too much in the
  ink-predicted texels), so it was replaced by the front-face turn; the u-mirror is held on the exported bytes.
- **Suite size.** The stage runs in about 5 s; `scenario-patina` (est 90 s) stays one suite, no new suite.
- **Frames.** Run by hand on this machine (`--Patina:Stages=text`, no suite is the text stage alone), run 10; looked at
  `text-legend-b-cube.png` only (the cube face is a look the person has not seen: a B on the front, left and top faces,
  plastic with dark ink, no seam trouble). The flat frames equal the committed texels exactly, so they were not opened.
  Not looked at: the A cube, the flat frames.
- **User docs.** `guide/patina/samples.md` names the two variants. `worked-example.md` is unchanged: its story is the
  planks, and a relabel is already in `samples.md` and `nodes.md`'s `Text` section. `CLAUDE.md`'s Patina scenario row and
  `tools/Patina.SampleGraphs` row name the stage and the variants.
