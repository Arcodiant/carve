# UVs

A face's UVs are one `[u, v]` per corner. They run as in glTF: (0, 0) is the texture's top-left, and v runs down. Every edit, `undo` and the `.carve` file carry them.

- `set_uvs` gives faces UVs by coordinates. On the unit cube this maps face 0 (corners `[0,3,2,1]`) to the whole texture: `{"faces":[{"face":0,"uv":[[0,0],[0,1],[1,1],[1,0]]}]}`.
- `project_uvs` projects faces: `planar` (one side of a thing), `box` (crates, rooms) or `cylindrical` (barrels, posts): `{"method":"box"}`, or `{"method":"planar","view":"+y","faces":[3],"into":[0,0,0.5,1]}` for the top into the left half.
- `unwrap` cuts the faces at their seams, flattens each island and packs them: `{}`. Mark the seams first with `mark_edges` and `seam`: `{"edges":[[0,3]],"seam":true}`. Each island must lie flat, so a closed box needs enough seams to unfold, and a cylinder needs one down its side and one round each rim. `unwrap` answers the island count, the worst stretch and its five largest islands (`verbosity: "full"` adds every island); its description works through a barrel.
- `render` with `mode` `checker` draws a checker at each face's UVs, with unmapped faces magenta. `samples/textures/checker.png` is the same checker as a file: bind it as a material's base colour (`define_material`) to see the checker in an exported `.glb`. `mode` `uvs` draws the layout flat, with seams in yellow.
- `render` with `mode` `uvs` and `meshes` draws the layouts of 1 to 16 meshes in one tile, to see a texture they share: `{"mode":"uvs","meshes":["housing","deck","door"]}`. Each mesh is solid in its own tint, named in a legend under the tile, and orange diagonal hatching marks where two or more meshes overlap. `labels` `faces` writes `mesh:face`. With `image`, the islands show the picture instead of the tints. The tile is drawn a little smaller to make room for the legend, so ask for `size` 1024 when there are many meshes.
- `check` warns of unmapped, flipped, zero-area and overlapping UV faces. It skips the overlap test on a tiling mesh (`wall`, `prism` and `sweep` mark theirs: their metre UVs repeat a texture); `unwrap` clears the mark, and `bake` needs that.

A part can show its UVs shifted without changing the mesh, so instances lay a texture on across each other: see `uv_offset` in [Parts and levels](parts.md).

## pack_uvs

`pack_uvs` packs the islands of several meshes into one shared tile, so every mesh can use one texture at one texel density: `{"meshes":["crate","plank"],"size":1024}`. It only moves, scales and turns islands by a quarter, never re-flattens or mirrors, so the seams and shapes you made stay. Use `unwrap` when a mesh needs flattening (it cuts, flattens and packs one mesh); use `pack_uvs` when the meshes already have UVs, from `unwrap`, `project_uvs` or `set_uvs`, and must share a tile. Every live face needs UVs.

- `meshes` names meshes or parts. A part packs the mesh it shows; an instance packs its source's mesh. Each mesh is packed once, so instances share its islands by construction.
- `density` is `"even"` (default: real size, the largest common scale that fits), `"keep"` (the islands' scales relative to each other as they are) or a number of texels per metre. A number that does not fit refuses the call and lists the islands that did not (`not_fitted`), with the largest density that does.
- `share` keeps deliberate sharing: each group is a list of `{"mesh":..., "face":...}`, one face per island, and the group's islands keep their layout relative to each other and move together. Islands that overlap in the input and are not in a group are separated, and `input_overlaps` lists them, including pairs across meshes, which are expected when each mesh was unwrapped to fill its own tile.
- `rotate: false` stops the quarter turns; a tall, narrow `into` can pack at a higher density that way, since a turned island is laid wider than tall.
- A mesh marked tiling is accepted and its mark cleared, so `bake` accepts it. One call is one `undo` step over every mesh, and a refused call changes nothing.
- A part showing a packed mesh whose `uv_offset` is not whole units is refused, as it would sample other islands of the tile; whole units are allowed. A fractional `uv_offset` set after a pack is not warned of.
- `check` still warns of an overlap inside one mesh, intended or not.

`samples/terminal-parts.carve` is the worked example: a deck, a housing and a door (with a second door instancing it), each unwrapped alone, then packed into one tile with the deck's two end faces shared.

`samples/barrel.carve` is the seamed, unwrapped barrel.
