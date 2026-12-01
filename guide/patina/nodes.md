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
  as a node) and `graph` (another `.texgraph` used as one node).
