# The carve and patina guide

How to install carve and patina and build them is in the [README](../README.md).
This folder is the user's guide: the [tool quick reference](tools.md), then a
page per area. Each tool's own description is the full account of a call, and
carve's `help` tool serves what did not fit in one.

- [Tool quick reference](tools.md): every tool of both servers, one line each.
- [Building, versions and test suites](building.md): the version from git tags, the update check and how to turn it off, and every test suite by tier.

## carve

- [From an empty file to a game](modelling.md): define, save, open, export, load in the game.
- [Scripts](scripts.md): `save_script`, `run_script`, the `.carvescript` language, reruns, `detach`, `delete_mesh` and part functions.
- [Asking the mesh](asking-the-mesh.md): `get_mesh`, `check`, `select`, `section`, `render`'s labels, sheets and layer views, and measuring between parts with `measure` and `cast_ray`.
- [Dense meshes](dense-meshes.md): warning grouping, `verbosity` and the result budget.
- [Cutting](cutting.md): plane cut, loop cut, bevel, solidify, knife, merge, delete, bridge, move, rotate, scale (with `symmetric`), align, mirror, and two worked shapes from a cylinder.
- [Several meshes, colours and smooth surfaces](meshes-colours-and-surfaces.md): named and interior meshes, `primitive`, `wall`, `prism`, `sweep`, groups, colours, shading, subdivide, tessellate, decimate, displace, bulge.
- [Parts and levels](parts.md): the part tree, instances, `uv_offset`, kept levels, scene export, and relationships between parts (`relate`, `unrelate`).
- [UVs](uvs.md): `set_uvs`, `project_uvs`, seams and `unwrap`, the checker and layout looks.
- [Materials and textures](materials.md): PBR materials, PNG and graph texture slots, and layer stacks (`define_layer`, `move_layer`, `delete_layer`).
- [Baked maps](baking.md): `bake`'s masks, base colour, curvature, occlusion, ORM and bevel normal maps.
- [Characters](characters.md): skeletons, weights, clips and skinned export.
- [Morph targets](morph-targets.md): `define_target`, `delete_target`, rendering and exporting them.

## patina

- [patina: texture graphs](patina/README.md), the overview, then
  [nodes](patina/nodes.md), [outputs and export](patina/outputs.md),
  [exposed parameters and graphs as nodes](patina/parameters-and-nested-graphs.md),
  [swatch](patina/swatch.md), [check](patina/check.md),
  [samples](patina/samples.md), [a worked example](patina/worked-example.md) and
  [what is slow or bounded](patina/limits.md).
