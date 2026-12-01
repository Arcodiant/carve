# A worked example

With patina started in the carve checkout (paths are relative to patina's
working directory, or absolute), grey stone bricks from the bricks sample:

1. `open` `{"path":"samples/graphs/bricks.texgraph"}`, then `get_graph` `{}`
   lists its parameters `jitter`, `mortar` and `tint`.
2. `swatch` `{"parameters":{"mortar":0.08,"tint":"#7a7a70"}}` shows the grey
   variant's sheet.
3. `check` `{"size":64,"parameters":{"mortar":0.08,"tint":"#7a7a70"}}` returns
   `"ok":true` and each output's statistics.
4. `export` `{"folder":"textures/bricks_grey","parameters":{"mortar":0.08,"tint":"#7a7a70"}}`
   writes `base_colour.png`, `normal.png`, `roughness.png` and `occlusion.png`,
   equal to those in `samples/graphs/bricks/variants/grey/`.
5. In carve, started in the same folder, with UVs on the faces (see [UVs](../uvs.md)):
   `define_material`
   `{"name":"bricks","base_colour_texture":"textures/bricks_grey/base_colour.png","normal_texture":"textures/bricks_grey/normal.png","metallic_roughness_texture":"textures/bricks_grey/roughness.png","occlusion_texture":"textures/bricks_grey/occlusion.png"}`,
   then `set_material` puts the bricks on them.
