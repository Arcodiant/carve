# Baked maps

`bake` writes PNG maps of one mesh, worked in its UV layout, for `define_material` to take as they come back. It changes nothing in the model (no undo step, nothing to save). The faces it bakes need UVs, and no two may share a texel.

- `maps` picks from `masks` (a grey mask for each face group and each material), `base_colour`, `curvature` (convex and concave edges, for wear in a texture graph), `occlusion`, `orm` (occlusion, roughness and metallic in one RGB file, as glTF reads them) and `normal` (the hard edges rounded over `bevel.width` metres, with no extra geometry). The default is `masks` and `base_colour`.
- `surface` gives a colour, roughness and metallic per group or material, a later entry winning a face two of them name. `occlusion` needs `occlusion.reach` in metres; `curvature` and `normal` need a `width` in their `curvature` and `bevel` blocks.
- `size` is a power of two from 64 to 4096 (default 1024) and `folder` defaults to `textures`, relative to carve's working folder. A bake always overwrites; the result gives each file's path in the form `define_material` takes, with its coverage and its range of values.
- Beyond the padding, where no island reaches, a mask and `occlusion` hold white and `curvature` 128, the values the mesh graph nodes read there, so a node and its bake are one image; `base_colour`, `orm` and `normal` hold black.

On `samples/wrench.carve` (`open` it first), the bake in `bake`'s own description, then a material from it:

1. `bake`: `{"mesh":"wrench","folder":"textures","size":512,"maps":["masks","base_colour","orm"],"surface":{"all":{"base_colour":"#80858A","roughness":0.4,"metallic":1},"rubber":{"base_colour":"#282A2E","roughness":0.88,"metallic":0},"red":{"base_colour":"#B02A22"}},"occlusion":{"rays":32,"reach":0.035}}`. It writes `textures/wrench.base_colour.png`, `textures/wrench.orm.png` and a mask for each group.
2. `define_material`: `{"name":"wrench","base_colour_texture":"textures/wrench.base_colour.png","metallic_roughness_texture":"textures/wrench.orm.png","occlusion_texture":"textures/wrench.orm.png"}`, the one ORM file in both slots.
3. `set_material`: `{"material":"wrench","group":"all"}`, the wrench's group of every face.
