# patina: texture graphs

`patina` is a second MCP server, beside carve, for texture graphs (D-7): an agent
defines a graph of nodes, edits it, reads it back, looks at it, measures it, and
saves it as a `.texgraph` file whose PNGs a carve material wears. Its entry in
`.mcp.json`, next to carve's, is in the [README](../../README.md#install).

Its tools: `define_graph` (the whole graph, as a `.texgraph` body), `nodes` (the
node catalogue), `edit_graph` (a list of operations, all or nothing: `set_node`,
`remove_node`, `connect`, `disconnect`, `set_params`, `set`, and
`set_parameter`, `set_parameters`, `remove_parameter` for exposed parameters),
`get_graph`, `save`, `open`, `push_snapshot` / `pop_snapshot` to try a change
and go back, `swatch`, `export` and `check`. Every fault names its node and its
port or parameter. A graph with faults can be opened and fixed with
`edit_graph`, but not saved, swatched, exported or checked. Each tool's
description says what it takes and returns, with worked examples; this page
is the overview.

## Pages

- [Nodes](nodes.md)
- [Outputs and export](outputs.md)
- [Exposed parameters and graphs as nodes](parameters-and-nested-graphs.md)
- [Looking: swatch](swatch.md)
- [Measuring: check](check.md)
- [Samples](samples.md)
- [A worked example](worked-example.md)
- [What is slow or bounded](limits.md)
