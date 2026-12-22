# Unreleased

- T-350: samples/textures/checker.png is the checker look's own texture (256 px, 8 cells), made by the sample-texture tool and held equal to it by a test, so a material can show the checker in an exported .glb
- T-349: Carve.Core packs the existing UV islands of several meshes into one tile at a size and pixel gutter, evening texel density, keeping share groups stacked, reporting occupancy, input overlaps and islands that do not fit
- T-351: render mode 'uvs' takes meshes: [...] and draws every listed mesh's islands in one tile, each mesh in its own tint with a legend, overlaps between meshes hatched
- T-352: pack_uvs packs the islands of several meshes into one shared UV tile (size, gutter, density, share, rotate) in one undo step, refusing unmapped faces and fractional uv_offsets and changing nothing on a failure
- T-355: A fresh agent gives three separately unwrapped meshes one shared UV tile at even density with pack_uvs, keeping a named share and finding a planted accidental overlap
- T-353: scenario-pack builds the terminal (housing, deck, two instanced cassette doors) through the tools, packs it into one tile with pack_uvs, checks density, shares, instances, refusals and undo by numbers, and saves and exports it
- T-354: scenario-pack's twelve views (fourteen captures, with `after-checker-below`) of the terminal before and after the pack, in the checker and uvs looks and through render_glb, each probe worked from the geometry, with breaks that fail them
