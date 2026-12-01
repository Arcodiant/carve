# Looking: swatch

`swatch` shows the open graph as an image, at a `size` from 32 to 2048, with a
`view`:

- `sheet` (the default): a column per output, flat over tiled 3 x 3 to show
  seams, beside a sphere wearing the material;
- `flat` or `tiled`: one `output` alone;
- `sphere` or `cube`: the material on a lit sphere, or on a cube showing three
  faces and their edges, turned by `angle`.

`tiling` (1 to 8) repeats the maps on the sphere and cube, to judge a material
at a texel density nearer a game's. The sphere and cube are drawn with the
engine's PBR material, lit as carve's `render` lights a model, so patina needs a
Vulkan device for `sheet`, `sphere` and `cube`; `flat` and `tiled` need none.
