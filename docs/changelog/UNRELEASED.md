# Unreleased

- T-350: samples/textures/checker.png is the checker look's own texture (256 px, 8 cells), made by the sample-texture tool and held equal to it by a test, so a material can show the checker in an exported .glb
- T-349: Carve.Core packs the existing UV islands of several meshes into one tile at a size and pixel gutter, evening texel density, keeping share groups stacked, reporting occupancy, input overlaps and islands that do not fit
