---
description: >-
  scenario-keyboard builds a 99-key keyboard with 98 legends from one shared atlas, renders it whole, far, close and grazing with no bleed between cells, saves, reopens and exports it
---
# T-404 — The keyboard

**Status:** Open

**Pri:** P1

**Milestone:** M-49

**Batch:** — (standalone)

**Depends on:** T-401, T-403

**Verify:** server-unit, scenario-parts

## Goal

M-49's content, from a plain launch of `carve`, through its tools only. A 99-key keyboard: 98 keys printed from one
82-entry atlas (`samples/graphs/keycaps.texgraph`, T-400) and one blank space bar. It is rendered whole, far, close
and grazing, checked for bleed between cells, saved, reopened and exported. The `.glb` carries one legend texture per
channel for all 98 legends.

## Scope

- **The model**, built by one script run through `run_script`, saved as `samples/keyboard.carve` with the script as
  `samples/keyboard.carvescript`:
  - `part keycap()`: an 18 x 18 x 8 mm box at the origin. Its +y face is the group `top`, projected to UV 0..1
    and wearing the material `legends`. The sides wear `plastic`.
  - `part spacebar()`: a box 189 x 18 x 8 mm (10u less the gap), all `plastic`, no entry.
  - `place` 98 keycaps at a 19 mm pitch by the agreed layout below, each followed by `use_entry {part: <name>,
    entry: <label>}`. Place the space bar too. Part names are `key_<row>_<col>`.
  - Materials:
    - `legends`: `base_colour_texture` and `roughness_texture` are `{graph: "graphs/keycaps.texgraph", output: ...,
      size: 2048}`;
    - `plastic`: the legend graph's plastic colour (`#d8d4c8`, roughness 0.6), so the key tops' plastic and the
      sides' agree.
  - Repeated legends name one entry: the numpad's digits, `-`, `.` and `/`, and the second `SHF`, `ALT` and `CTL`.
- **The agreed layout** (the person, 2026-12-23). Columns are 1u, with column 0 at the left. Rows run from 0 at the
  back to 5 at the front:

  ```
  ESC F1  F2  F3  F4  F5  F6  F7  F8  F9  F10 F11 F12 PRT
  `   1   2   3   4   5   6   7   8   9   0   -   =   BS    INS HOM PGU   NUM /   *   -
  TAB Q   W   E   R   T   Y   U   I   O   P   [   ]   \     DEL END PGD   7   8   9   +
  CAP A   S   D   F   G   H   J   K   L   ;   '   RET                   4   5   6
  SHF Z   X   C   V   B   N   M   ,   .   /   SHF               ^       1   2   3   ENT
  CTL ALT [_____ blank space bar (no legend) _____] ALT CTL  <   v   >     0   .
  ```

  - The main block is columns 0 to 13.
  - The nav cluster is columns 15 to 17, rows 1 and 2. `^` is column 16, row 4; `<`, `v` and `>` are columns 15
    to 17, row 5.
  - The numpad is columns 19 to 22, rows 1 to 5.
  - The space bar spans columns 2 to 11 of row 5.
  - That is 98 legend keys and 1 blank, 99 in all.
- **Views** (work every view's sight lines and the pixel footprint of a key top from the geometry **before**
  capturing; put any miss to the person in one question). Each view is captured twice, by `render` and by
  `render_glb` of the export, which must agree by the D-6 rule as `scenario-labels` holds it:
  1. **whole**: three-quarter from the front left, the board filling the frame;
  2. **far**: the same direction, with the board about 20% of the frame's width. A key top is then a few pixels,
     and mips 3 to 4 are in play;
  3. **close**: from above at about 60°, on `ESC F1 F2` and `` ` 1 2 ``, the cells' edges legible;
  4. **grazing**: along row 2 from its left end, at about 10° elevation.
- **Numbers, not only looks** (the thresholds come from the frames' own materials, probed on the first run and put
  to the person before they are pinned):
  - **close:** each of the six key tops has ink in its central half, and no ink in the outer ring of its top face.
    The ring is the bleed check at mip 0 to 1. Sides and gaps read plastic.
  - **far:** the space bar's top (no entry) and the key sides hold no texel darker than the plastic's
    threshold.
  - **whole and grazing:** every legend key's top centre is ink-bearing, and the space bar's is not. Find a key's
    pixel from the camera, not by hand.
  - `render_glb` equals `render` in each view, within the rule `scenario-labels` uses.
- **Through the tools, also:**
  - `use_entry` with `F13` is refused, naming the nearest entries, and nothing changes.
  - One key is relabelled (`key_3_0` from `CAP` to `ESC`), shown in a close frame, then put back.
  - `save`, `open`: the frames are byte-identical.
  - `export` `keyboard.glb`, with these asserted from the file:
    - one image per legend channel (2), shared by all 98 keys;
    - no PNG beside the file;
    - glTF meshes as T-403 counts them;
    - no triangle beyond 99 boxes'.
- **The suite:** a new `scenarios/Carve.Scenario.Keyboard` project in `Carve.slnx`, and `scenario-keyboard` in
  `tests.json` (`regression`), with a timeout sized from a measured run. Add it to this task's `**Verify:**` line once it is in `tests.json`: lint refuses a suite that does not exist yet.
- **The person's look pass** on the four views' frames, both renders. It is the first time 98 cells are seen
  together. Plan the hand-off before it, as T-391 did. The goldens and thresholds land on the review of the agent that
  checks the frames.
- **Docs:** `guide/materials.md`'s atlas section links the keyboard as the full example. `README.md` is unchanged
  unless the samples list is there.

## Notes

- **Ruled by the person at planning (2026-12-23):**
  - the layout above;
  - 1u legend keys and a blank space bar;
  - repeated legends share entries;
  - 128-px cells in a 2048 atlas with 8 px of dilated padding.
- **What the bleed checks can show** (from the engine's docs). The engine's mips are a box-filter blit of the whole
  image, so past mip 3 neighbours may meet. Here every cell's edge is plastic, so a far key top averages towards its
  own legend and plastic. A far frame showing a foreign legend's ink is a fault to raise, not a threshold to widen.
  Any threshold that cannot pass goes to the person; do not loosen it.
- **Content-heavy, and it draws many frames:** Sonnet, two agents, handing off before the look review.
- `cairn test artifacts` writes `test-artifacts/` by default, which is not to be committed (M-47's retro, twice).
  Pass `--out` under `artifacts/`, or check `git status` before every commit.
- Show the landing with `git log origin/milestone/M-49`, not only `VERIFY PASS`.
- No sound or motion is added, so there is no listening or real-time pass.
