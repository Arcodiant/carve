---
description: >-
  Named graph outputs packed into one texture with padding, and a key top or part instance pointed at an entry by name
---
# M-49 — A shared label atlas

**Status:** Planned

**Depends on:** M-47, M-36

**One-liner:** *Named graph outputs packed into one texture with padding, and a key top or part instance pointed at an entry by name*

## What this milestone delivers

A keyboard repeats a few keycap shapes with many legends. Patina packs named graph outputs into one texture, and
Carve points a face or part instance at an entry by name.

- Deterministic UV rectangles for a requested texture size and pixel padding; entries that do not fit are named.
- An entry applied to a key top or part instance without shifting the surrounding plastic texture. Repeated legends
  share one entry.

Content: a 99-key keyboard with 98 printed legends from [M-47](M-47-text-as-a-mask.md)'s text masks and one blank
key, rendered and exported, checked close up and from a distance for bleed between cells.

## Why

From the VT-82 terminal build's revised requests (2026-12-20, draft 3). It complements
[M-36](M-36-parts-written-once.md)'s `uv_offset`, which shifts a whole part's UVs, and `project_uvs` `into` a known
rectangle. [M-44](M-44-uv-islands-packed-across-meshes.md) is the different operation of packing meshes' existing UV
islands.

## Open at planning

- How a face addresses an entry: by a second UV set, by remapping the label faces' UVs into the entry, or by a
  material per entry.
- Whether the atlas is a graph output of its own or a new file Carve reads.
- Mip bleed: padding alone, or edge dilation too.

**Decided at planning (2026-12-23).** Every ruling below is the person's, each on the option recommended to them,
except where it says otherwise.

- **Addressing: the label faces' UVs are remapped into the entry's cell.** The UV box of the faces carrying an entry
  is mapped affinely onto the cell when the mesh is drawn or exported. Every other face (the plastic) keeps its UVs.
  - The entry's **name** is stored, not UVs, and resolved when drawn, so a re-packed atlas re-points every face.
  - The two other options were ruled out:
    - a second UV set: Carve has one UV set, with no `TEXCOORD_1` in the core, export or render, and the engine's
      PBR path reads one, so it would be an engine need;
    - a material per entry: the engine ignores `KHR_texture_transform` (engine need 9), so each would bake its own
      texture.
  - An instance with its own entry exports as its own glTF mesh, as an instance with its own `uv_offset` does today.
  - Kept in Carve file version 18 (M-47's slot parameters are 17), written only when used. Re-read the free version
    at dispatch.
- **The atlas is a graph output: an `atlas` node in patina.** Its outputs are a nested graph's outputs, evaluated
  once per named entry with that entry's parameters and packed into one texture.
  - Carve's graph slot, bake, cache and export, and patina's `export`, `swatch` and canary, all work on it
    unchanged.
  - It is not a new file: a `.texatlas` would need new slot kinds and patina tools, and patina's `define_graph` and
    `export` descriptions are full.
  - Patina's swatch sheet already has a caption texture called a "label atlas" (M-28). It is unrelated, and this
    milestone's node is `atlas`.
- **Units: pixels at a declared size.** The node's `size`, `cell` and `padding` are pixels of its own `size`, so a
  cell's UV rectangle is the same at every output size.
  - An output size that would make a cell or its padding fractional is a fault.
  - This keeps both the spec's "pixel padding" and patina's rule that a node's parameters are relative to the
    image.
- **Packing: a row-major grid of equal square cells** (the planner's, since graph outputs are square). Entry order
  alone places them, so appending never moves an earlier entry.
- **Mip bleed: padding filled by dilation**, each padding texel copying its cell's nearest edge texel, 8 px by
  default.
  - The engine's mips are a box-filter blit of the whole image (its `textures-and-models` guide), so a grid atlas
    bleeds at coarse levels whatever the padding.
  - The claim is that mips 0 to 3 are clean, held by an engine-free test. Past that the docs say neighbours may
    meet.
  - On this content every cell's edge is plastic, so it does not show.
- **Faults and warnings:**
  - **Refused at the call**, and nothing changes:
    - an entry that does not fit, or a duplicate name: a graph fault naming every one, which refuses
      `define_material` as M-47's overflow rule does;
    - an unknown entry, with the nearest names listed;
    - a face with no UVs;
    - a face whose material has no atlas.
  - **Warned, never refused,** at `open` and `check`: an entry that has left its atlas since. Such faces draw with
    their own UVs.
- **The tool: a new `use_entry {mesh, faces, entry}` / `{part, entry}`** (the person chose it over the recommended
  arguments on `set_material` and `define_part`).
- **The planner's defaults, not put to the person:**
  - a fractional `uv_offset` on a part with an entry is refused (M-44's rule for `pack_uvs`);
  - outside the padded cells the atlas is 0;
  - the legend's text `size` is measured as the largest that sets all 82 labels on one line (M-47's retro: size the
    box for the longest label, since an overflow is refused).
- **Checked at planning, not left to a task:**
  - one UV set, and no texture transform (above);
  - per-face materials exist (`FaceStyle`);
  - patina nodes can expose several outputs (the nested `graph` node does);
  - the content's numbers: 82 entries of 128 + 2 × 8 at 2048 give a stride of 144, 14 across and 6 rows; 1024 holds
    only 49;
  - M-47's `legend.texgraph` (size 0.6 in a 0.8 box) cannot set a 3-letter label, so the content has its own legend
    graph;
  - description room (limit 3,686): `set_material` about 2,087, `define_part` about 2,997, `pack_uvs` 3,252.
    `project_uvs` (3,682), `define_material` (3,678), `render`, and patina's `define_graph` and `export` are full,
    and no task adds to them except `define_graph`'s node index, which T-400 makes room for.
- **No sound or motion** is added, so there is no listening or real-time pass. The person's look pass is on
  T-404's frames, the first sight of 98 cells together.

**The agreed sketch** (the person, 2026-12-23):

```
ESC F1  F2  F3  F4  F5  F6  F7  F8  F9  F10 F11 F12 PRT
`   1   2   3   4   5   6   7   8   9   0   -   =   BS    INS HOM PGU   NUM /   *   -
TAB Q   W   E   R   T   Y   U   I   O   P   [   ]   \     DEL END PGD   7   8   9   +
CAP A   S   D   F   G   H   J   K   L   ;   '   RET                   4   5   6
SHF Z   X   C   V   B   N   M   ,   .   /   SHF               ^       1   2   3   ENT
CTL ALT [_____ blank space bar (no legend) _____] ALT CTL  <   v   >     0   .

98 legend keys (1u, one keycap part placed 98 times) + 1 blank space bar = 99 keys
82 unique entries -> atlas 2048, cells 128 + 8 px padding (stride 144):

+--------------------------------------------------+ 2048
|[ESC][F1 ][F2 ] ... 14 cells a row ... [`  ][1  ] |
|[2  ][3  ] ...                                    |
| ... 6 rows, 82 cells, rows 1-5 full, row 6: 12   |
|            (unused below y = 864)                |
+--------------------------------------------------+
Each cell = keycap-legend.texgraph (plastic + ink) at 128 px,
its 8 px border dilated from its own edge.
```

**Order.**

| Wave | Tasks | Model |
|---|---|---|
| 1 | T-399 (the layout) | Sonnet |
| 2 | T-400 (the node and the keycap atlas sample) | Opus, two agents |
| 3 | T-401 (patina's scenario) beside T-402 (`use_entry` on faces) | Sonnet; Opus, two agents |
| 4 | T-403 (`use_entry` on instances) | Sonnet |
| 5 | T-404 (the keyboard) | Sonnet, two agents, handing off before the look review |

T-401 and T-402 share only `CLAUDE.md`; keep both sides. M-48 (Active) also adds a stage line to `PatinaStages.cs`,
which only grows.

## Required tasks

- [ ] [T-399](../tasks/T-399-atlas-layout-in-patina-graphs.md) — Patina.Graphs packs named entries into one square texture: deterministic cell rectangles for a size, cell and padding, and every entry that does not fit named in a fault
- [ ] [T-400](../tasks/T-400-the-atlas-node.md) — An atlas node packs a nested graph's outputs, once per named entry with its own parameters, into one texture whose cell padding is dilated from each cell's edge; the keycap legend atlas sample
- [ ] [T-401](../tasks/T-401-the-atlas-in-patina-s-scenario.md) — scenario-patina opens the keycap atlas, shows it in every swatch view, refuses an atlas too small for its entries, and compares its export byte for byte with the sample
- [ ] [T-402](../tasks/T-402-use-entry-points-faces-at-an-atlas-entry.md) — A new use_entry tool points a mesh's faces at an atlas entry by name: their UVs are mapped into the entry's cell at render and export, the plastic around them untouched, kept in Carve file version 18
- [ ] [T-403](../tasks/T-403-use-entry-on-part-instances.md) — use_entry points a part instance at an atlas entry, so instances of one keycap carry different legends; each such instance exports as its own mesh
- [ ] [T-404](../tasks/T-404-the-keyboard.md) — scenario-keyboard builds a 99-key keyboard with 98 legends from one shared atlas, renders it whole, far, close and grazing with no bleed between cells, saves, reopens and exports it

## Retrospective
