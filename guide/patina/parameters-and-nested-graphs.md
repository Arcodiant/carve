# Exposed parameters and graphs as nodes

A graph may declare `parameters`, each driving one or more node parameters
(`"layout.gap"`) and taking the narrowest range of what it drives; `get_graph`
lists them, and `edit_graph`'s `set_parameters` changes them. `swatch`, `export`
and `check` take `parameters` for that call only, so one graph gives variants
without being changed.

A parameter may also drive a node's string parameter, a label of 1 to N UTF-16
code units (most characters are 1, an emoji 2; `\n` breaks a line): its value
is a JSON string and its range the shortest `maxLength` among the nodes it
drives. All it drives must be strings, and `min` and `max` on it are a fault.
`{"parameters":{"title":"SATURN"}}` sets it for a call; a number there is
refused, here for a `text` node's `text`, which takes 512:
`parameters['title']: is 3, but must be a text of 1 to 512 UTF-16 code units`.

A `graph` node uses another `.texgraph` by `path`, relative to the file of the
graph that uses it (a graph never saved: patina's working directory). Its other
parameters are the nested graph's exposed parameters by name; its inputs are
the nested graph's `input` nodes, so a reusable graph can be a filter; its
outputs are the nested graph's outputs (`wall.base_colour`). Graphs that use
these, or an `image` node, are format version 2; every other file is written as
version 1.

An `image` node covers the whole square whatever the PNG's size: at the graph's
size it is read texel for texel, at any other bilinear and wrapping, so it
tiles (below half the graph's size it reads the 2x2 texels around each centre,
so a line one texel thin can drop out). `kind: normal` decodes each channel as
2c / 255 - 1 and makes the vector unit length, as `height_to_normal` gives it. It reads 8-bit greyscale, grey +
alpha, RGB and RGBA PNGs, not interlaced, and ignores alpha; a missing file or
one it does not read is a fault on its `path`. `open` and `get_graph` name the
file it reads, and a carve material's graph slot is baked again when the PNG
changes.

In carve, a material's graph slot sets a graph's parameters for itself (`parameters` on the slot), so one graph such as `legend.texgraph` labels many surfaces; see [Materials](../materials.md#one-graph-many-labels).
