---
description: >-
  An atlas node packs a nested graph's outputs, once per named entry with its own parameters, into one texture whose cell padding is dilated from each cell's edge; the keycap legend atlas sample
---
# T-400 — The atlas node

**Status:** In Progress

**Pri:** P1

**Milestone:** M-49

**Batch:** — (standalone)

**Depends on:** T-399

**Verify:** patina-unit, graphs-unit

## Goal

An `atlas` node in patina's library. It evaluates one nested graph once per named entry, each entry with its own
parameters, and packs every output of that graph into one texture, laid out by T-399's `AtlasLayout`. Each cell's
padding is filled from the cell's own edge, so mips take nothing from a neighbour through level 3. It comes with its
content: the keycap legend graph and the 82-entry keycap atlas that M-49's keyboard wears.

## Scope

- **The node** (`src/Patina.Graphs/Nodes/AtlasNode.cs`, registered in `NodeRegistry`):

  ```
  NODE  atlas   (no inputs; its outputs are the nested graph's outputs, by role or name,
                 referenced as the nested `graph` node's are)
    graph    path to a .texgraph beside this graph (as the `graph` node names one)
    entries  [{"name": "A", "parameters": {"label": "A"}}, ...]   1..1024, names unique, 1..32 chars;
             parameters are the nested graph's exposed parameters (GraphParameters.WithOverrides)
    size     the layout's own size in pixels, a power of two 64..8192   default: the graph's size
    cell     pixels at `size`, a power of two 8..2048                    default 128
    padding  pixels at `size`, 0..64                                    default 8
  ```

  - Evaluated at an output size, the layout is `AtlasLayout.ScaledTo(outputSize)`. Each entry's cell is the nested
    graph evaluated at the scaled cell size with that entry's overrides, and written into its cell.
  - **Repeated legends share one entry.** Two keys that print `1` both name the entry `1`. Two entries with equal
    parameters but different names are two cells, and that is allowed.
  - **Padding is dilated.** Each padding texel takes the value of the nearest texel of its own cell: an edge texel
    straight out, a corner texel in the corner squares. Every channel of every output is treated alike. Outside the
    padded blocks every output is 0.
  - **Faults** (they refuse, as every graph fault does; a carve slot on such a graph is refused at
    `define_material`): every fault from `AtlasLayout`; a nested graph that reads the mesh or has `input` nodes; an
    entry parameter the nested graph does not expose, or a value of the wrong kind (as `WithOverrides` words it); a
    nested graph with faults, prefixed by the entry's name; a nested graph's text overflow (M-47's rule), named
    with the entry.
  - **Notes** (never refuse): a nested graph's notes (a missing glyph), each prefixed `entries['<name>']: `.
  - **Determinism.** The node is deterministic and tiled like every node (D-7). Cells may be evaluated in parallel,
    but the bytes must not depend on the order.
- **Mip bleed claim, held by a test** (`graphs-unit` or `patina-unit`, engine-free). Use an atlas whose cells are
  each one flat, distinct colour, with padding 8. Box-filter the image 2 x 2 per level, as the engine's linear blit
  does. At levels 1, 2 and 3, every texel whose footprint lies in a cell's padded block holds exactly that cell's
  colour. At level 4, say in the test's comment that neighbours may meet. A second case with padding 0 must fail
  the same check at level 1, which shows the check can fail.
- **Content (the mechanic's own, as a priority):**
  - `samples/graphs/keycap-legend.texgraph`: ink on plastic as `legend.texgraph` (M-47), with `base_colour` and
    `roughness`.
    - Its text `size` is the largest, to 0.01, at which **every one of the 82 labels below** lays out on one line
      in its box with no note and no fault. Measure it with the layout code; do not guess it.
    - It names `../fonts/IBMPlexSans-Bold.ttf` (M-47's committed font). The `label` parameter defaults to `A`.
  - `samples/graphs/keycaps.texgraph`: one `atlas` node over `keycap-legend.texgraph`, `size` 2048, `cell` 128,
    `padding` 8, 82 entries in this order. Each entry's name is its label:

    ```
    ESC F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12 PRT
    ` 1 2 3 4 5 6 7 8 9 0 - = BS INS HOM PGU NUM / *
    TAB Q W E R T Y U I O P [ ] \ DEL END PGD +
    CAP A S D F G H J K L ; ' RET
    SHF Z X C V B N M , . ^ ENT
    CTL ALT < v >
    ```

    `base_colour` and `roughness` outputs are wired from the atlas's.
  - The committed export PNGs beside it, made by `tools/Patina.SampleGraphs` as the other samples' are, and the
    **canary**: a pinned hash of `keycaps`' `base_colour` at 2048.
  - Patina's sample tests that open every sample keep passing with the two new ones.
- **Time.** Measure `keycaps` at 2048 in Release and Debug, and record the times under `### As built`. If Release
  is over 10 s, stop and ask before going on. Carve bakes it at `define_material` and caches it, and T-404's
  scenario pays for it once.
- **Tool text and docs:**
  - the `nodes` entry for `atlas` (parameters, faults, the dilation, the mip claim and its limit);
  - `define_graph`'s node index gains `atlas`. It was 3,675 of 3,686 at M-47's planning, and M-47 trimmed it, so
    re-measure. Make room by moving text into `nodes`, as T-388 did, never by raising the limit;
  - `guide/patina/` gains an atlas page (or a section in its node-library page), with the keycap sample as the
    worked example, linked from the guide's index. `QuickReferenceTests` must pass.

## Notes

- **Ruled by the person at planning (2026-12-23):**
  - the atlas is a node whose outputs are the nested graph's;
  - padding is filled by dilation from each cell's edge, default 8 px, so mips 0 to 3 are clean;
  - layout units are pixels at a declared `size`;
  - repeated legends share one entry, by name;
  - an entry that does not fit is a fault naming every one.
- **This decides a node format that Carve reads (T-402) and implements a new kind of evaluation:** many nested
  evaluations, not the nested `graph` node's inline expansion. It is design-heavy: Opus, and expect two agents.
- **Ask, don't land:** a fill value outside the cells other than 0, a different dilation rule, or a mip claim that
  does not hold at level 3 goes back to the person.
- **Write under `### As built`, for T-401, T-402 and T-404:**
  - how an output of the atlas node is referenced in an `output` node's input;
  - the measured text `size` and the widest label;
  - the times;
  - the canary's hash;
  - the API Carve should use to find "the atlas layout that feeds output X of graph G": it is either one atlas
    node, or a fault (T-402 needs this; put it in `Patina.Graphs`);
  - the description lengths.
- **Byte-comparing checks:** every committed sample PNG and `PngWriterTests`' canary must not move. If one does,
  stop and ask.
- **Files:** `Nodes/AtlasNode.cs`, `NodeRegistry`, the validator if it must know the node, `tools/Patina.SampleGraphs`,
  the two samples and their PNGs, the tests, the `nodes` text, `define_graph`'s index, and the `guide/patina/` pages.
  `CLAUDE.md`'s *Layout* row for `Patina.Graphs`: add one clause. T-401 and T-402 both start after this task lands,
  run side by side, and both edit `CLAUDE.md`. On a conflict, keep both sides.

### As built

Agents: the first on Opus 5.5 (node, file form, validator, samples, tests, `nodes` text); the second on Opus 5.5
(legend size fix, check pin, guide, docs). The PNG word checks ran on Sonnet subagents.

- **File form.** `entries` is a new value kind (`ParamValueKind.Entries`, `ParamEntry(Name, Parameters)` in `TextureGraph.cs`;
  `ParamKind.Entries`, `ParamSpec.Entries`, `ParamSpec.OptionalInt` in `NodeType.cs`). The reader takes an array whose first item
  is an object as entries, with only `name` and `parameters` allowed. The writer puts one entry on each line. `atlas` is format
  version 2.
- **The node.** `src/Patina.Graphs/Nodes/AtlasNode.cs` (`AtlasNode`, `AtlasOutput`, `AtlasPlan`), registered in `NodeRegistry`.
  Parameters as the spec: `graph`, `entries`, `size` (default the graph's), `cell` 128, `padding` 8. Cells are evaluated in
  parallel, one evaluator per entry, held for the last size. A cell under 32 texels is evaluated at 32 and box-filtered down.
- **Referencing an output** (T-401, T-402): as a `graph` node's, `"in": "keys.base_colour"` (or `keys.<name>` for a named output).
  Inside, `GraphValidator.Atlas(...)` analyses the nested graph once per entry and stands in one resolved node for each nested
  output, id `<node>/<output>`. `Expand` refuses a nested file that holds an atlas.
- **A cell's UV rectangle** (T-402): `GraphValidator.AtlasFeeding(TextureGraph graph, string output, NodeRegistry? registry = null)
  : AtlasFeed(string? Node, AtlasLayout? Layout, string? Fault)`. It returns the one atlas node an output reads, followed all the
  way up, or else a fault: the graph has faults, it has no such output, or the output reads no atlas or more than one. Then
  `Layout.Find(name)?.Uv` gives `[u0, v0, u1, v1]`, v down, exactly the cell (T-399). Nodes between the atlas and the output are
  not checked: a transform would move texels off the cells.
- **Samples.** `samples/graphs/keycap-legend.texgraph` (128) and `samples/graphs/keycaps.texgraph` (2048, 82 entries), with PNGs
  under `samples/graphs/keycap-legend/` and `samples/graphs/keycaps/`, made by `tools/Patina.SampleGraphs`. That tool now prints
  ms per graph. No other sample PNG moved.
  - **Text size 0.35, widest label `HOM`.** Measured by
    `AtlasNodeTests.The_legend_size_is_the_largest_to_0_01_that_sets_every_label`. The first agent measured 0.55, because the test
    looked only for faults and notes. The text node breaks a line too wide for its box rather than faulting, so ESC, F10, ALT and
    others wrapped onto a clipped second line, and a subagent's look at the PNGs caught it. The test now also requires
    `TextLayout.Lay(...).Lines.Count == 1`.
  - **Canary**, `keycaps` base_colour at 2048 (SHA-256 of `OutputImage.Rgba8`'s 8-bit RGBA bytes):
    `fea2797bc4b9f7f31ec1fac4bde5c1bbfcba6f2bd44472d98e1817ac742c66cd`.
  - **Word checks (Sonnet subagents).** Labels are in spec order, each on one line and unclipped (rows 0, 2 and 5 checked at full
    scale, rows 1, 3 and 4 at half scale). Every padding ring equals the nearest texel of its own cell (0 mismatches in both atlas
    PNGs). base_colour is RGB 0 outside the blocks. roughness.png's R is 255 there: that is the PNG packing's occlusion default in
    R, and the roughness itself (G) is 0.
- **Times, keycaps at 2048** (the `tools/Patina.SampleGraphs` run). Release, first agent at size 0.55, cold: 337 ms base_colour,
  413 ms both outputs. Release, second agent at 0.35: 134 ms and 215 ms. Debug, at 0.55: 722 ms and 1,254 ms.
- **Mip claim.** `AtlasNodeTests` builds a flat-colour atlas with padding 8 and box-filters it 2 x 2 per level. Every texel at
  levels 1 to 3 whose footprint lies in a cell's padded block is exactly that cell's colour. With padding 0 the same check fails
  at level 1.
- **check on keycaps (Waystone's filter's ruling, not the person's; for the person to confirm or overturn).** The atlas fails
  three of check's rules, and each follows from what an atlas is:
  - base-colour-range on base_colour. 59% of texels are the black gutter and the space after cell 82, which are 0 by the
    planning ruling.
  - does-not-tile on base_colour and on roughness. An atlas is not a repeating texture.

  `CheckSamplesTests.SampleGraphs` skips any graph holding an `atlas` node, by type. `keycap-legend` still checks clean.
  `The_keycaps_atlas_raises_exactly_its_three_problems` pins exactly those three, by rule and output, plus the 59%. It also shows
  the pin fails without the roughness output. Check's rules are unchanged. T-405 (off-milestone) asks whether check should
  understand atlases. T-401's scope now expects these three problems.
- **Other test changes.** `GraphFaultTests`' type list gains `atlas`. NestedGraphTests' expansion test skips atlas graphs, as it
  skips `graph` ones.
- **Description lengths.** define_graph's is 3,130 (limit 3,686), with `atlas` in its index. The `nodes` entry for `atlas` is
  1,586. Its worked example packs `bricks.texgraph` twice (`NodeCatalogue.WorkedAtlas`).
- **User docs.** `guide/patina/nodes.md` gains an Atlas section, with the parameters, scaling, dilation, the mip claim and its
  limit at level 4, the faults and the keycaps worked example. It is linked from the Structure bullet, and the guide index
  already links `nodes.md`. `guide/patina/samples.md` gains a keycap-legend and keycaps entry. `CLAUDE.md`'s `Patina.Graphs`
  Layout row gains one clause.
- **Not done, by choice.** `edit_graph`'s `params` cannot set `entries`, because `ParameterOverrides.Read` takes no array of
  objects; `define_graph` can. A broken nested graph's fault repeats once per entry.
