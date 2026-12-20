# Carve

Carve is a 3D modelling tool for Claude agents, served over MCP. An agent
defines meshes by coordinates or from primitives, edits them with tools (move,
extrude, cut, bevel, mirror, subdivide, displace), asks the mesh questions (`check`,
`select`), looks at it through offscreen renders, gives it UVs, materials,
parts, a skeleton, clips and morph targets, and exports a `.glb` that a game on
the [Empyrean](https://www.nuget.org/packages/Arcodiant.Empyrean) engine loads
as it is.

**patina** is its sister server for texture graphs: an agent builds a graph of
nodes, looks at it on a swatch, measures it with `check`, and exports PNGs a
carve material wears, or names the graph in a material directly.

`bevel` chamfers edges by a width, for example the three top edges and the
front-right vertical edge of a block, `bevel {"edges":[[3,2],[2,6],[6,7],[1,2]],"width":0.1}`,
which on the coloured block, smooth with its top-front edge hard, gives
`samples/bevelled-block.carve`.

A material can carry a stack of layers, each laid where its mask is (faces, a group or material, a baked occlusion or curvature map, a breakup graph) in one of seven blend modes: `define_layer` adds or replaces a layer by name, `move_layer` reorders and `delete_layer` removes; `get_mesh` reads the stack back. `render` and `export` flatten the stack into the material's slot PNGs on each mesh that wears it, at the largest `size` any graph of the stack names or base PNG slot's width, rounded up to a power of two and capped at 4096, and never below 1024 when no graph names a size (see [Materials](guide/materials.md)). `render` with `layer` `{material, name}` draws that layer alone over flat grey (`show` `layer`, the default) or its mask in grey (`show` `mask`); the `uvs` look's `image` `{material, layer, mask: true, size}` lays the mask under the layout. `samples/crate-layered.carve` is the worked example: a 0.6 m planked crate with 8 cm bands and 5 cm corner posts, a green `paint` layer on two planks a side and a `dirt` layer from the baked occlusion; open it, `render` it (add `layer` to see one layer alone) or `export` it to a `.glb`, and `scripts/run-layered-scenario.ps1` rebuilds it through the tools and checks every layer.

## Install

Add both servers to the `.mcp.json` of the project whose agent should model
(change the paths to where this repo is checked out; leave out `patina` if you
do not need texture graphs):

```json
{
  "mcpServers": {
    "carve": {
      "command": "dotnet",
      "args": ["run", "--project", "C:/path/to/carve/src/Carve.Server", "--no-launch-profile"]
    },
    "patina": {
      "command": "dotnet",
      "args": ["run", "--project", "C:/path/to/carve/src/Patina.Server", "--no-launch-profile"]
    }
  }
}
```

It needs the [.NET 10 SDK](https://dotnet.microsoft.com/download) and a Vulkan
device (a GPU with a current driver). Every package, including the engine,
comes from nuget.org, so the first `dotnet run` restores everything. There is no
window; every look is an offscreen render. If no device is found the server
stays up and `render` says so. Paths the tools take are relative to the folder
the server was started in.

Each tool's description is complete enough to use the tool and stays under
Claude Code's cut of a tool description (4,096 characters; each is held to
3,686). What does not fit is in carve's `help` tool: `help {}` lists its entries
and topics, `help {"tool":"render"}` gives one tool's full reference, and
`help {"topic":"warnings"}` or `help {"topic":"scripts"}` a topic. A
description ends with `More: help ...` when it has one.

## Build and test

```
dotnet build Carve.slnx
dotnet test tests/Carve.Core.Tests --filter "Tier!=regression"
dotnet test tests/Carve.Server.Tests --filter "Tier!=regression"
```

Those two need no GPU and are what CI runs. The version comes from the
`vX.Y.Z` git tags, so fetch them. The other suites, the update check and how to
turn it off are in [Building, versions and test suites](guide/building.md).

## Documentation

- [The guide](guide/README.md): a page per area, from an empty file to a game
  through cutting, UVs, materials, baking, characters and morph targets, and
  patina's nodes, outputs, swatch and check.
- [Tool quick reference](guide/tools.md): every tool of carve and patina, one
  line each, with its key arguments and where to read more.
- The samples in `samples/` are named in the guide pages that use them.

## License

Carve is released under the [MIT license](LICENSE).
