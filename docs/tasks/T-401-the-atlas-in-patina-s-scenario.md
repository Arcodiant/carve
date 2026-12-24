---
description: >-
  scenario-patina opens the keycap atlas, shows it in every swatch view, refuses an atlas too small for its entries, and compares its export byte for byte with the sample
---
# T-401 — The atlas in patina's scenario

**Status:** In Progress

**Pri:** P1

**Milestone:** M-49

**Batch:** — (standalone)

**Depends on:** T-400

**Verify:** patina-regression, scenario-patina

## Goal

The atlas is seen working in the real `patina`, from a plain launch, through its tools only. The keycap atlas is
opened, looked at in every swatch view, relabelled, refused when too small, and exported byte for byte equal to the
committed sample.

## Scope

- **A new stage file**, `scenarios/Carve.Scenario.Patina/AtlasStage.cs`, and its one line in `PatinaStages.cs`
  (`base` picks it up). Through the tools:
  1. `open` `samples/graphs/keycaps.texgraph`, which must be copied into the run folder with its nested graph and
     font, as the other stages copy samples. `check` reports no fault and no note.
     (T-400: `check` reports exactly three problems, base-colour-range on base_colour and does-not-tile on base_colour and on
     roughness, by Waystone's filter's ruling. Expect those three, as `CheckSamplesTests` pins them. T-405 asks whether that changes.)
  2. `swatch` in every view (`sheet`, `flat`, `tiled`, `sphere`, `cube`), captured. The flat view is the one judged
     for legibility. On it, measure and assert:
     - each of four named cells (`ESC`, `A`, `0`, `>`) has ink texels inside its cell rectangle (from T-399's
       layout, scaled to the swatch size);
     - each cell's padding ring has no ink;
     - outside the padded blocks the texels are 0.
  3. `export` at 2048: every output equals the committed PNGs byte for byte (`ExportMatch`, as the other samples
     do).
  4. `export` at 512: the layout scales (cell 32, padding 2). Assert the `A` cell's rectangle from the layout, and
     ink inside it.
  5. **Refused, nothing changed:**
     - `edit_graph` sets `size` 1024 on the atlas node. The fault names the 33 entries that no longer fit and says
       2048 holds them all. `get_graph` then reads as before.
     - `edit_graph` adds an entry named `A` a second time: a duplicate-name fault.
     - `export` at 64, where the padding would be fractional, is refused, naming the smallest allowed size.
  6. `edit_graph` adds an entry `FN` at the end, and `export` at 2048 again. Every earlier cell's texels are
     unchanged (compare the 82 old cells), and the new cell is at the next grid slot. Then `pop_snapshot` or a
     re-`open` puts it back.
- **Frames:** the five swatch views, plus a close crop of the flat sheet's top-left 4 x 2 cells at 1:1 (cells,
  padding and the dilated edge visible), and the 512 export's `A` cell crop. Look at each frame. A cell whose
  legend is clipped, off-centre or illegible goes to the person, with the frame.
- **Suite size:** time the stage. If `scenario-patina` (`base`) would pass 80% of its timeout in `tests.json`, give
  the stage its own selection and suite (as T-172 split the library) rather than raise a timeout.
- **Docs:** none beyond T-400's, unless the stage shows the guide's example is wrong. Say which under
  `### As built`.

## Notes

- **The texel numbers** come from T-399's `AtlasLayout`, called by the scenario, not retyped: 2048, 128 + 2×8, a
  stride of 144, 14 across. At 1024 the stride is 144, 7 across, 49 fit, and 82 − 49 = 33 do not.
- **`PatinaStages.cs` only grows.** M-48 (Active) also adds a stage line there. On a conflict, keep both sides.
- Sonnet. This draws new frames, so plan a hand-off at the look review if the context runs long.
- `cairn test artifacts` writes `test-artifacts/` by default, which is not to be committed (M-47's retro, twice
  now). Pass `--out` under `artifacts/`, or check `git status` before every commit.
- Show the landing with `git log origin/milestone/M-49`, not only `VERIFY PASS`.
