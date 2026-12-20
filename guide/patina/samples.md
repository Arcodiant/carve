# Samples

`samples/graphs/` holds a graph per material, each with its exported PNGs and
its swatch sheet in a folder of its name: `planks`, `cobblestones`, `bricks`
(with mortar, tint and jitter exposed; `bricks/variants/grey/` is its grey stone
variant), `fabric`, `marble` (veins by `blend`'s `difference`), `painted-metal`,
`floor-tiles`, `grime` (a filter graph with an `input`), `old-wall` (the
bricks and the grime used as `graph` nodes) and `bevelled-slabs` (a stone bump
laid by `normal_blend` over a bevel normal baked by carve's `bake`, read by an
`image` node from `bakes/slabs.normal.png`; `bakes/slabs.carve` is the 4 x 4
slabs it was baked from, `bake` `normal` at 256 with `bevel.width` 0.02).
`weathered-iron` and `weathered-staves` read the mesh (`mesh_curvature`, `mesh_occlusion`,
`mesh_mask`, `mesh_position`): patina has no mesh, so it evaluates those nodes on neutral
stand-ins (curvature 0.5, occlusion 1, mask 1, position `#808080`) and says so in `get_graph`,
`open`, `swatch`, `export`, `check` and `save`, also for a graph that nests one (the node
named as expanded, `g/edges`); the real maps come from the mesh when a carve
material names the graph. Their PNGs are the neutral ones (`wear` and `grime` are black),
so `check` reports `one-value` on those two outputs and nothing else, its fix saying they may be
flat only because the mesh inputs are neutral here: to see the real map, draw it in carve with
`render` mode `uvs` and the graph as `image`, and if it is flat there too, widen its levels (any
output reading a mesh node, nested or not, is told the same).
`breakup` (T-266) gives the layered crate's masks their breakup, two grey outputs read by a
layer mask's `breakup` term: `speckle`, crisp chips that leave about 85% of the paint (85.1% at 128
or more), and `grime`, soft blotches over about 31%. It reads no mesh; on the crate the mask
multiplies it with its other terms at the mask's size (`samples/crate-layered.carve`: paint is
`faces` times `speckle`, dirt an inverted occlusion range times `grime`).
`crate-planks` (T-270) is `planks` tuned for the layered crate: sixteen planks across the image (a 13.2 cm pitch at the crate's
0.4735 UV per metre, so twenty grooves close round its 2.64 m ring), grooves about 1 cm wide in a darker wood tone (half the wood's value, not black) with a soft edge.
`planks` itself is unchanged.
`samples/graphs/faults/` holds two graphs that `check` finds faults in.
