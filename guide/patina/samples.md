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
`breakup` gives the layered crate's masks their breakup, two grey outputs read by a
layer mask's `breakup` term: `speckle`, crisp chips that leave about 85% of the paint (85.1% at 128
or more), and `grime`, soft blotches over about 31%. It reads no mesh; on the crate the mask
multiplies it with its other terms at the mask's size (`samples/crate-layered.carve`: paint is
`faces` times `speckle`, dirt an inverted occlusion range times `grime`).
`crate-planks` is `planks` tuned for the layered crate: sixteen planks across the image (a 13.2 cm pitch at the crate's
0.4735 UV per metre, so twenty grooves close round its 2.64 m ring), grooves about 1 cm wide in a darker wood tone (half the wood's value, not black) with a soft edge.
`planks` itself is unchanged.
`legend` and `screen` (T-388) are drawn by the `text` node in `samples/fonts/IBMPlexSans-Bold.ttf`, each
with its string exposed as the parameter `label`: `legend` (256) is a key's legend, `A` at size 0.6 centred in
`[0.1, 0.1, 0.8, 0.8]`, light plastic `#d8d4c8` with dark ink `#202020` blended by the mask and a roughness of 0.6 on
the plastic and 0.3 on the ink; `screen` (512) is a screen label, `SATURN` at size 0.22 centred in
`[0.05, 0.25, 0.9, 0.5]`, dark glass `#0c1410` with a named output `glow`, the mask through `gradient_map` from black
to phosphor green `#40ff70`. `export {"folder": "out", "parameters": {"label": "B"}}` draws another string; the
committed variants are `legend/variants/b/` (the legend with `label` `B`) and `screen/variants/titan/` (the screen with
`label` `TITAN`), the same PNGs `export` writes with those parameters, or after `edit_graph` `set_parameters` has set the
label.
`keycap-legend` (128) is `legend` sized for an atlas cell: its text size, 0.35, is the largest at which every one of
the 82 keyboard legends lays out on one line in its box. `keycaps` (2048, T-400) packs it once per legend with an
`atlas` node, 82 cells of 128 with 8 of padding (see [Nodes](nodes.md#atlas)).
`phosphor-trace` is an oscilloscope screen drawn by two `path` nodes: a faint graticule and a waveform
clipped at the screen's right edge, blurred and added back as a glow, then coloured black to `#40ff80`;
it has the named output `glow` beside its base colour. Its swatch sheet: [swatch](../../samples/graphs/phosphor-trace/swatch.png).
`orbits` is two circular orbits (each two `A` arcs) round a small filled planet and a transfer Bézier that leaves the inner orbit,
crosses the outer and is clipped at the screen rect's right edge, drawn by four `path` nodes, joined by `blend` `max` and coloured by `gradient_map`. Its swatch sheet: [swatch](../../samples/graphs/orbits/swatch.png).
`ringed-planet` is a planet (a filled `arc`) with a tilted ring passing behind it: the ring's back half (`start` 180,
`sweep` 180) is blended under the planet and its front half (`start` 0, `sweep` 180) over it, then the grey is coloured
by `gradient_map`. Its swatch sheet: [swatch](../../samples/graphs/ringed-planet/swatch.png).
`bezel` is a screen bezel drawn by `rounded_rect` and `path` nodes: a stroked rounded frame, a row of
tick marks in one `path`, and four filled keys, one turned 8 degrees about its own centre and clipped
at its `rect`'s bottom edge; grey tones coloured by a gradient map, base colour only. Its swatch sheet: [swatch](../../samples/graphs/bezel/swatch.png).
`samples/graphs/faults/` holds two graphs that `check` finds faults in.
