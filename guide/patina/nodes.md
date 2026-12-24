# Nodes

`nodes {}` lists every node type with its inputs, outputs, parameters (kind,
range, default) and a worked example; `nodes {"type":"tiles"}` gives one.

- Sources: `noise` (value noise), `worley` (cells), `fbm` (layered noise),
  `gradient`, `colour`, and the patterns `tiles` (tiles and bricks, with gaps,
  bevel and jitter), `stripes` and `shape` (a circle, square, ring, diamond or
  polygon in each cell of a grid), and `image` (a PNG read in by `path`,
  relative to the graph's file, as `colour`, `grey` or `normal`: a map carve's
  `bake` wrote, such as a bevel normal, beside the generated ones).
- Filters: `levels`, `blend` (`mix`, `multiply`, `add`, `subtract`,
  `difference`, `min`, `max`; `difference` against a flat level draws a thin
  line where a noise crosses it), `warp` (domain warp), `blur`, `gradient_map`,
  `transform` (offset, tile, mirror, free rotation and scale), `distance` (from
  a mask's edge), `height_to_normal` and `normal_blend` (a detail normal laid
  over a base normal by reoriented normal mapping, so a bump keeps its tilt on a
  bevel; `strength` 0 to 1 fades the detail).
- Structure: `output` (one per role), `input` (an image input of a graph used
  as a node), `graph` (another `.texgraph` used as one node) and `atlas`
  (another `.texgraph` evaluated once per named entry and packed into one
  texture, [below](#atlas)).

## Atlas

`atlas` (version 2) evaluates one nested graph once per named entry, each with
its own parameters, and packs every output of that graph into one texture of
equal square cells, row by row from the top left. Its outputs are the nested
graph's, referenced as a `graph` node's are: `keys.base_colour`, `keys.glow`.

| Parameter | What it is |
|---|---|
| `graph` | a `.texgraph` beside this graph, as `graph` names one |
| `entries` | `[{"name": "A", "parameters": {"label": "A"}}, ...]`: 1 to 1,024, names unique, 1 to 32 characters; `parameters` are the nested graph's exposed ones |
| `size` | the layout's size in pixels, a power of two 64 to 8,192 (default the graph's size) |
| `cell` | a cell in pixels at `size`, a power of two 8 to 2,048 (default 128) |
| `padding` | pixels round each cell at `size`, 0 to 64 (default 8) |

Exported at another size the whole layout scales with it; a size at which a
cell or its padding is not a whole number of texels is a fault naming the
smallest size allowed. The padding is dilated: each padding texel takes the
nearest texel of its own cell, so the 2 x 2 box-filtered mips at levels 1, 2
and 3 take nothing from a neighbour with padding 8 (at level 4 neighbours may
meet). Outside the padded cells every output is 0.

Two keys that print the same legend share one entry by name. Entries that do
not fit are one fault naming every one, with the smallest size that holds all.
A nested graph that reads the mesh or has `input` nodes is refused, as is an
entry parameter the nested graph does not expose; a nested fault or a note (a
missing glyph) is named with its entry, `entries['F11']: ...`.

The worked example is `samples/graphs/keycaps.texgraph`: one `atlas` node over
`keycap-legend.texgraph` (ink on plastic, the label `A` by default), 82 entries
named by their legends (`ESC`, `F1`, ... `>`), `size` 2048, `cell` 128,
`padding` 8, its `base_colour` and `roughness` the atlas's. Carve's parts point
at one entry each by name.

## Text

`text` (version 2) draws a string in a font into an antialiased grey mask, 1 in
the glyphs and 0 elsewhere, so one string can drive a base colour, a roughness
or a glow through the other nodes. It has no inputs and one output, `out`.

```json
"label": {"type": "text", "params": {"text": "SATURN", "font": "../fonts/IBMPlexSans-Bold.ttf",
  "size": 0.22, "box": [0.05, 0.25, 0.9, 0.5], "align": "centre", "valign": "middle"}}
```

- **Fonts by path.** `font` is a `.ttf` or `.otf` file, relative to the graph's
  file as `image`'s `path` is, and read when the graph is validated, so a
  missing, unreadable or refused file (a `.ttc` collection, a file that is not a
  font) is a fault on `font`. There is no default font, and no weight: the file
  is the weight, so name a bold file for bold. `open` lists the font among the
  files the graph reads.
- **UV units.** `size` is the em height as a part of the image height (0.005 to
  1); `box` is `[x, y, w, h]` in 0..1 with y down, as texels are; `spacing` is
  added after each letter as a part of the em (-0.5 to 1). Lines break at spaces
  past the box's width, `\n` breaks one, and pairs are kerned by the font's GPOS
  table. All of it is in UV units, so the mask is the same at every export size
  and tile size.
- **Clipping.** A texel whose centre lies outside `box` is 0. Text is clipped,
  never wrapped: unlike the pattern nodes, a glyph crossing the image's edge does
  not come back on the far side.
- **Lines the box cannot hold are a fault.** A line whose middle (half way
  between its ascent and descent) falls above or below the box refuses the graph,
  saying how many lines and which way: make the box taller, the size smaller or
  the text shorter, or set `valign`.
- **Notes.** What the mask draws but you may not expect is named in `notes`,
  which never refuse the graph: a character the font has no glyph for (drawn as
  the font's `.notdef` box), and a glyph wider than the box (clipped).
  `get_graph`, `open`, `export` and `swatch` give each as a `note:` line, and
  `check` among its `notes`:

  ```
  note: nodes['label'].params['text']: IBMPlexSans-Bold.ttf has no glyph for U+4E2D (at codepoint 3 of the text); it is drawn as .notdef
  ```

Expose `text` as a string parameter (`"label": {"value": "SATURN", "drives":
["label.text"]}`, see
[parameters](parameters-and-nested-graphs.md)) to set it per call with
`swatch`'s, `export`'s or `check`'s `parameters`.

## Drawing

A drawing node draws one mark where it is placed, as an antialiased greyscale
mask. Coordinates are the image's own UV: u right, v down, 0 to 1. Every
drawing node shares these parameters:

- `rect` `[u0, v0, u1, v1]` (default `[0, 0, 1, 1]`): the mark is clipped to it,
  by area, and never wraps across the image's edge. It does not move or scale
  the mark.
- `width`: the stroke's full width as a part of the image's side, 0 to 0.25
  (default 0.004). A stroke thinner than a texel is not widened; it fades.
- `fill`: `stroke`, `fill` (nonzero winding, as SVG) or `both`.
- `rotation`: degrees, -360 to 360, about the centre of `rect`.

Texels at an outline or at `rect`'s edge are sampled 8 x 8, so a mark exported
larger and scaled down agrees with itself within 4 levels.

- `path`: SVG path data `d` with the commands `M L H V Z C S Q T A` (lower case
  relative, implicit repeats as SVG has them), at most 16,384 characters, for
  example `"M 0.1 0.6 L 0.3 0.4 0.5 0.6"` or `"M 0.1 0.7 C 0.2 0.2 0.5 0.2 0.6
  0.6 S 0.9 0.9 0.95 0.5"`. `S` and `T` reflect the last control point of the
  curve before them (else start at the pen). `A` is `rx ry x-axis-rotation
  large-arc sweep x y` as SVG has it, rotation in degrees, sweep 1 clockwise as
  seen, radii too small scaled up to fit; write its two flags apart from the
  numbers (`1 0 1 x y`, not `101 x y`). Curves are cut into chords within the
  flattening bound. Any other command is a fault naming its place. Every point
  and `A` radius, also once scaled up to fit, must lie within ±16 (UV, either
  way), and a mark may flatten to
  at most 4,194,304 points at 8192, the largest size; both are checked when the
  graph is, so a graph that checks clean draws at every size.
- `arc`: an elliptical arc, or a whole ellipse, from `centre` `[u, v]`,
  `radii` `[rx, ry]` (each above 0, up to 1, along the ellipse's own axes),
  `tilt` (degrees, the ellipse's own turn), `start` and `sweep` (degrees,
  `sweep` -360 to 360, default 360 = the whole ellipse, closed). Angles run
  from +u toward +v, and v is down, so they run clockwise as seen: `start` 0 is
  3 o'clock, 90 is 6 o'clock, and a positive `sweep` goes on clockwise; `tilt`
  and `rotation` turn the same way. `fill` on an open arc fills the segment its
  chord cuts off, as SVG fills an open path. Faults: a radius of 0, and a
  `sweep` of 0 with `fill` or `both`. A tilted ring passing behind a planet is
  two `arc` nodes (see `ringed-planet`).
- `rounded_rect`: `centre` `[u, v]` and `size` `[width, height]` (each 0 to 1, the
  full width and height) and `radius` (0 to 0.5, held to half the shorter side;
  0 is sharp). Unlike `path`, its `rotation` turns it about its own `centre`, not
  `rect`'s. `rect` only clips. Corners are quarter arcs flattened to 1/256 texel
  so a stroked bezel agrees with itself across sizes.
