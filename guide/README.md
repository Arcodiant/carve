# The carve and patina guide

How to install carve and patina and build them is in the [README](../README.md).
This folder is the user's guide: the [tool quick reference](tools.md), then a
page per area. Each tool's own description is the full account of a call, and
carve's `help` tool serves what did not fit in one.

- [Tool quick reference](tools.md): every tool of both servers, one line each.
- [Building, versions and test suites](building.md)

## carve

- [From an empty file to a game](modelling.md): define, save, open, export, load in the game.
- [Scripts](scripts.md): `save_script`, `run_script` and the `.carvescript` language.
- [Asking the mesh](asking-the-mesh.md): `get_mesh`, `check`, `select`, `section`, `render`'s labels and sheets.
- [Dense meshes](dense-meshes.md): warning grouping, `verbosity` and the result budget.
- [Cutting](cutting.md): plane cut, loop cut, knife, merge, delete, bridge, move, rotate, scale, align, mirror.
- [Several meshes, colours and smooth surfaces](meshes-colours-and-surfaces.md): `primitive`, groups, colours, shading, subdivide, tessellate, decimate, displace.
- [Parts and levels](parts.md)
- [UVs](uvs.md)
- [Materials and textures](materials.md)
- [Baked maps](baking.md)
- [Characters](characters.md): skeletons, weights, clips and skinned export.
- [Morph targets](morph-targets.md)

## patina

- [patina: texture graphs](patina/README.md), the overview, then
  [nodes](patina/nodes.md), [outputs and export](patina/outputs.md),
  [exposed parameters and graphs as nodes](patina/parameters-and-nested-graphs.md),
  [swatch](patina/swatch.md), [check](patina/check.md),
  [samples](patina/samples.md), [a worked example](patina/worked-example.md) and
  [what is slow or bounded](patina/limits.md).
