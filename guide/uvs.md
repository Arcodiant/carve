# UVs

A face's UVs are one `[u, v]` per corner. They run as in glTF: (0, 0) is the texture's top-left, and v runs down. Every edit, `undo` and the `.carve` file carry them.

- `set_uvs` gives faces UVs by coordinates. On the unit cube this maps face 0 (corners `[0,3,2,1]`) to the whole texture: `{"faces":[{"face":0,"uv":[[0,0],[0,1],[1,1],[1,0]]}]}`.
- `project_uvs` projects faces: `planar` (one side of a thing), `box` (crates, rooms) or `cylindrical` (barrels, posts): `{"method":"box"}`, or `{"method":"planar","view":"+y","faces":[3],"into":[0,0,0.5,1]}` for the top into the left half.
- `unwrap` cuts the faces at their seams, flattens each island and packs them: `{}`. Mark the seams first with `mark_edges` and `seam`: `{"edges":[[0,3]],"seam":true}`. Each island must lie flat, so a closed box needs enough seams to unfold, and a cylinder needs one down its side and one round each rim. `unwrap` answers the island count, the worst stretch and its five largest islands (`verbosity: "full"` adds every island); its description works through a barrel.
- `render` with `mode` `checker` draws a checker at each face's UVs, with unmapped faces magenta. `samples/textures/checker.png` is the same checker as a file: bind it as a material's base colour (`define_material`) to see the checker in an exported `.glb`. `mode` `uvs` draws the layout flat, with seams in yellow.
- `render` with `mode` `uvs` and `meshes` draws the layouts of 1 to 16 meshes in one tile, to see a texture they share: `{"mode":"uvs","meshes":["housing","deck","door"]}`. Each mesh is solid in its own tint, named in a legend under the tile, and orange diagonal hatching marks where two or more meshes overlap. `labels` `faces` writes `mesh:face`. With `image`, the islands show the picture instead of the tints. The tile is drawn a little smaller to make room for the legend, so ask for `size` 1024 when there are many meshes.
- `check` warns of unmapped, flipped, zero-area and overlapping UV faces. It skips the overlap test on a tiling mesh (`wall`, `prism` and `sweep` mark theirs: their metre UVs repeat a texture); `unwrap` clears the mark, and `bake` needs that.

A part can show its UVs shifted without changing the mesh, so instances lay a texture on across each other: see `uv_offset` in [Parts and levels](parts.md).

`samples/barrel.carve` is the seamed, unwrapped barrel.
