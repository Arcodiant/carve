---
description: >-
  scenario-labels builds a key labelled A and a screen reading SATURN through the tools, relabels them B and TITAN, saves, reopens and exports; the .glb has no PNG beside it and no extra triangle
---
# T-391 — The labelled key and screen in carve

**Status:** Done

**Pri:** P1

**Milestone:** M-47

**Batch:** — (standalone)

**Depends on:** T-389, T-390

**Verify:** server-unit, scenario-materials, scenario-labels

## Goal

M-47's content, from a plain launch of `carve`, through its tools only. A key labelled `A` and a screen reading
`SATURN` are relabelled `B` and `TITAN` by `define_material`, then saved, reopened and exported. Both changes show
in `render` and in the `.glb`, with no PNG beside the model and no triangle beyond the two plain boxes'.

## Scope

- **`scenarios/Carve.Scenario.Labels`**, a new scenario (CLAUDE.md's *Writing a scenario*), joining `Carve.slnx`,
  with stages in the order of `LabelsStages.cs`. It copies `samples/graphs/legend.texgraph`, `screen.texgraph`, their
  variants' PNGs (the expected texels) and `samples/fonts/` into the run folder.
  - **`BuildStage.cs`**, following the agreed sketch (M-47's file). Metres, y up.
    - **The key**: a `primitive` box 0.018 × 0.008 × 0.018 at x −0.10. Its top face gets UVs 0..1 by
      `project_uvs` and material `key-legend`: `legend.texgraph`, `base_colour` and `roughness` (as
      `metallic_roughness_texture`), `parameters: {"label": "A"}`. Its other faces are `key-plastic`, `#d8d4c8`.
    - **The screen**: a box 0.16 × 0.09 × 0.01 at x 0.06, standing, its +z face UV 0..1 and material `screen-label`:
      `screen.texgraph`, `base_colour`, and `glow` as `emissive_texture`, with `{"label": "SATURN"}`. Its other faces
      are `bezel`, `#202428`.
    - `check` is silent.
  - **`SeenStage.cs`**, each frame at A/SATURN, then again after the relabel:
    - **frames**: front; three-quarter; close on the key top (zoom); grazing on the screen;
    - every pixel is worked from the geometry and from the texels of the committed PNGs (base and variants), by a
      ray test and `ColourRule.cs`, linked as scenario-materials does;
    - the ink of `A` lies where the texels put it, and the glow of `SATURN` is brighter than the glass by a stated
      luma margin;
    - each shaded frame holds a luma spread of at least 25.
  - **`RelabelStage.cs`**:
    - `define_material` `key-legend` with `{"label": "B"}` and `screen-label` with `{"label": "TITAN"}`;
    - the `baked:` lines show the two slots rebaked and nothing else;
    - the frames change where the glyphs change and nowhere else.
  - **`SavedStage.cs`**:
    - `save` as `labels.carve` (version 16, T-390), compared with `samples/labels.carve`, which this task commits,
      written by the scenario's save;
    - `open`: the four frames are byte-identical;
    - `export` into `game/Content/models/labels.glb` of the run folder;
    - `render_glb` against `render`, front and three-quarter, under D-6's frame rule (`ComparisonPng.cs` linked),
      with a control that must fail.
  - `CARVE_LABELS_BREAK` makes it wrong on purpose, and it must fail:
    - `old-label` (the A texels expected after the relabel);
    - `mirror`;
    - `glow-dark`;
    - `parameters-dropped` (the reopen expected to show A).
- **`tests/Carve.LabelsLoad.Tests`** (`CARVE_LABELS_RUN`, skipped when unset), run last by
  `scripts/run-labels-scenario.ps1`. A skipped test fails the run.
  - The `.glb` is read through `IModelGeometryLoader.Load` with no warning.
  - Its four materials' textures are byte-equal, as decoded RGBA, to the `B` and `TITAN` variants' PNGs:
    `base_colour`, `roughness` packed as the export packs it, and `glow`.
  - **No PNG and no file but the `.glb`** in the content folder.
  - **Triangle count** equals that of the same two boxes with plain colours: 24, worked in the test from the boxes,
    not read from the file.
  - `samples/labels.carve` equals the saved file by content.
- **Suite** `scenario-labels` in `tests.json` (`regression`), with the run script as its command, and the samples,
  fonts and graphs among its inputs. Add it to this task's `**Verify:**` line once it is in `tests.json`: lint refuses
  a suite that does not exist yet, so the plan could not name it. Time it, and say the time under `### As built`.
- **`CLAUDE.md`**: the scenario's Layout row, the load tests' row, the run script's row, and `samples/labels.carve`
  in the samples row.
- **User docs**: `guide/materials.md` links the labelled key as the worked case (T-390 wrote the section), and the
  samples list names `labels.carve`.

## Notes

- **Ruled by the person at planning (2026-12-20):** the sketch, the relabel through `define_material`'s
  `parameters`, and the A/SATURN to B/TITAN content.
- **The person's look pass.** Before the frames are taken as right, show the person the A/SATURN and B/TITAN frames
  (front, three-quarter, close) and get their go on the ink and glow as carve lights them. M-27 lesson: plan a look
  against how carve lights it, not only how swatch draws it.
  - A colour or margin they change goes into the sample graphs through T-388's samples and their PNGs, with their
    ruling. Never loosen a check.
  - M-47 adds no sound or motion, so there is no listening or real-time pass.
- **It is heavy**: a new scenario, many frames, a load-test project and a review stop. Plan it as two agents: build
  and checks, then the frame review and the person's look ruling (M-30 lesson: a content member is a look loop).
- **Frames**: look at every frame from the verify run (`cairn test artifacts scenario-labels`), and say which you
  looked at.
- **Files**: all new (`scenarios/Carve.Scenario.Labels/*`, `tests/Carve.LabelsLoad.Tests/*`,
  `scripts/run-labels-scenario.ps1`, `samples/labels.carve`), plus `Carve.slnx`, `tests.json`, `CLAUDE.md` and the
  guide page. Nothing else runs beside it.

### As built

Two agents, both Sonnet 5.5 (claude-sonnet-5-5): the first built the scenario and checks, the second did the frame review and the person's look ruling.

- **Built:** `scenarios/Carve.Scenario.Labels` (Build, Seen, Relabel, Saved stages; `LabelsWorld.cs` the shared checks), `tests/Carve.LabelsLoad.Tests` (four checks), `scripts/run-labels-scenario.ps1`, suite `scenario-labels` in `tests.json`, `samples/labels.carve` (version 16, byte for byte the scenario's save). `GeneratedFileTests.Samples()` excludes `labels.carve` as it does `crate-layered.carve` (that theory holds samples to versions 2 to 10). All four `CARVE_LABELS_BREAK` values (`old-label`, `mirror`, `glow-dark`, `parameters-dropped`) were run and each fails the scenario.
- **User docs:** `guide/materials.md` (the worked case, the sample named) and the `CLAUDE.md` rows. No tool or README change.
- **Suite time:** `scenario-labels` ran 50 to 74 s in `verify` (estimate 120 s).
- **Frames looked at:** by hash the 14 frames are 8 distinct images; opened all 8 (front, three-quarter, close-key and grazing-screen, each A/SATURN and B/TITAN). The reopened and glb frames are byte-equal to the B/TITAN ones and were not opened. Copies in `artifacts/M-47/T-391/round-1/` (the G: drive was missing). Ink dark and legible on the key, glow green and crisp on the dark glass, TITAN narrower than SATURN as the relabel should be, no artefacts.
- **The person's ruling (round 1):** approved, with the thresholds confirmed as chosen: plastic and glass within 3 luma of the colour rule (windows plastic +-8, glass +-6); ink 0 to 37 above the matte prediction (window -6 to +45); ink at least 60 luma darker than plastic; glow at least 60 luma over glass; relabel changes glyph-class sites by at least 40 luma and others by no more than 3, nothing outside the two label faces. No colour changed.
- **Surprising:** `check` needs `mesh` with two meshes; the first frame renders bake four slots; `define_material` replacing a material bakes only that material's slots.
- **Version 17, not 16.** At the rebase onto `main`, after M-44 took Carve file version 16 for LODs, slot parameters became version 17 (version 16 + parameters), by the person's ruling. `samples/labels.carve` was saved again by the scenario and now says `"carve": 17`.
