# Outputs and export

An `output` node has a role: `base_colour`, `normal`, `roughness`, `metallic`,
`occlusion`, `height`, or a name of its own (a mask, written as `<name>.png`).
`export` writes them as `<folder>/<role>.png` at a size you name, a power of two
from 32 to 8192 (default the graph's own), ready for a carve material's texture
slots: `base_colour.png` for `base_colour_texture`, `normal.png` for
`normal_texture`, `roughness.png` for `metallic_roughness_texture`,
`occlusion.png` for `occlusion_texture`. `roughness.png` is a glTF
metallic-roughness image: roughness in green, the graph's `metallic` in blue (0
when it has none), so metallic has no file of its own. `height` and named
outputs are grey (or sRGB, for a colour named output) and have no slot. The same
graph at the same size always exports the same bytes on one runtime, and those
bytes are the ones .NET 10's zlib writes: another runtime version may write other
bytes for the same texels (the texels do not change).
