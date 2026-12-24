# Tool quick reference

Every tool of both servers, one line each, grouped by area. A required argument
is in **bold**. The tool's own description is the full account of a call; where
it ends `More: help {...}`, carve's `help` tool serves the rest (`help {}` lists
the entries and the topics). The guide pages tell how the tools work together.

`QuickReferenceTests`, in `tests/Carve.Server.Tests` for carve and
`tests/Patina.Server.Tests` for patina, fail when a tool the server serves is
missing from its tables, or a table names one it does not serve.

## carve

Most tools that change the model also take `mesh` (which mesh, once there is
more than one) and `verbosity` (`silent`, `summary` or `full`; see
[Dense meshes](dense-meshes.md)). They are left out below. A `vertices`,
`edges` or `faces` argument of ids also takes a `select` query,
`{"where": "..."}`, matched when the call runs ([Scripts](scripts.md)).

### Making meshes

| Tool | What it does | Key arguments | More |
|---|---|---|---|
| `define_mesh` | Defines one mesh from vertex coordinates and faces | `name`, **`vertices`**, **`faces`**, `drop_targets`, `interior` | [Modelling](modelling.md), `help {"tool":"define_mesh"}` |
| `primitive` | Makes a box, cylinder, cone or sphere, seamed and unwrapped | **`kind`**, `name`, `size`, `radius`, `height`, `segments`, `rings`, `centre` | [Meshes, colours and surfaces](meshes-colours-and-surfaces.md) |
| `wall` | Makes a wall with window and door openings, closed, UVs in metres | **`length`**, **`height`**, **`thickness`**, `name`, `openings` | [Meshes, colours and surfaces](meshes-colours-and-surfaces.md), `help {"tool":"wall"}` |
| `prism` | Pushes a flat outline with holes out to a depth, closed, wound outward or inward, UVs in metres | **`outline`**, **`depth`**, `name`, `holes`, `inward` | [Meshes, colours and surfaces](meshes-colours-and-surfaces.md), `help {"tool":"prism"}` |
| `sweep` | Carries a flat outline along a path, open or closed, outward or inward, UVs in metres | **`outline`**, **`path`**, `name`, `closed`, `up`, `inward` | [Meshes, colours and surfaces](meshes-colours-and-surfaces.md), `help {"tool":"sweep"}` |
| `clear` | Empties the model in one undo step | | [Modelling](modelling.md) |
| `undo` | Steps the model back one change (the last 100 are kept) | | [Modelling](modelling.md) |
| `delete_mesh` | Removes one whole mesh by name | **`mesh`** | [Scripts](scripts.md) |

### Editing

| Tool | What it does | Key arguments | More |
|---|---|---|---|
| `move` | Moves vertices, edges or faces by an offset | `vertices`, `edges`, `faces`, **`by`**, `symmetric` | [Cutting](cutting.md) |
| `rotate` | Turns them about an axis through a pivot | **`axis`**, **`angle`**, `pivot`, `symmetric`, `transform_targets` | [Cutting](cutting.md) |
| `scale` | Scales them about a pivot | **`by`**, `pivot`, `symmetric`, `transform_targets` | [Cutting](cutting.md) |
| `align` | Moves a whole mesh so a bound of it sits on a value or another mesh's bound | **`axis`**, **`side`**, **`to`**, `gap` | [Cutting](cutting.md) |
| `mirror` | Copies faces across an axis plane, welded on it | **`axis`**, `at`, `faces` | [Cutting](cutting.md) |
| `extrude` | Pushes faces out along their normals, with walls | **`faces`**, **`distance`**, `inset` | [Modelling](modelling.md) |
| `subdivide` | Catmull-Clark subdivision, 1 to 3 levels | **`levels`** | [Meshes, colours and surfaces](meshes-colours-and-surfaces.md) |
| `tessellate` | Cuts faces into flat triangles, ready to displace | **`max_edge`**, `faces`, `group` | [Meshes, colours and surfaces](meshes-colours-and-surfaces.md) |
| `decimate` | Thins a densely displaced region back to the triangles its shape needs | `tolerance`, `max_faces`, `faces`, `group` | [Meshes, colours and surfaces](meshes-colours-and-surfaces.md) |
| `displace` | Moves vertices along their normals by a graph or noise | **`source`**, **`amount`**, `midlevel`, `axis`, `pin_border`, `refine`, `vertices`, `faces`, `group` | [Meshes, colours and surfaces](meshes-colours-and-surfaces.md), `help {"tool":"displace"}` |
| `bulge` | Bends or dishes faces with their rim fixed | `depth` or `rim_angle`, `faces` or `group`, `profile`, `axis` | [Meshes, colours and surfaces](meshes-colours-and-surfaces.md), `help {"tool":"bulge"}` |

### Cutting

| Tool | What it does | Key arguments | More |
|---|---|---|---|
| `plane_cut` | Splits or slices the mesh with a plane | **`point`**, **`normal`**, `keep`, `fill`, `faces` | [Cutting](cutting.md) |
| `loop_cut` | Runs edge loops round a band of faces | **`edge`**, **`at`** | [Cutting](cutting.md) |
| `bevel` | Rounds edges by a width, flat or in 1 to 8 segments, at any vertex | **`edges`**, **`width`**, `segments` | [Cutting](cutting.md), `help {"tool":"bevel"}` |
| `solidify` | Gives the whole mesh a wall: a second shell and rims, mitred at corners | **`thickness`**, `offset` | [Cutting](cutting.md), `help {"tool":"solidify"}` |
| `knife` | Cuts a path of surface points into faces | **`points`**, `closed` | [Cutting](cutting.md) |
| `delete` | Deletes vertices and faces, leaving tombstones | `vertices`, `faces` | [Cutting](cutting.md) |
| `merge_faces` | Merges connected faces into one | **`faces`** | [Cutting](cutting.md) |
| `bridge` | Joins two open loops with a band of quads | **`loops`** | [Cutting](cutting.md) |

### Asking and looking

| Tool | What it does | Key arguments | More |
|---|---|---|---|
| `get_mesh` | Reads a mesh back, whole or in parts | `include`, `faces`, `target`, `level` | [Asking the mesh](asking-the-mesh.md), `help {"tool":"get_mesh"}` |
| `check` | Lists what is wrong, by element id (a graph's glyph notes among its `notes`); warns of an LOD over its budget, a cut naming a part that is gone, and a collision part that is not convex, is wound inward, has over 256 points or spans no volume | `targets` | [Asking the mesh](asking-the-mesh.md), `help {"tool":"check"}`, `help {"topic":"warnings"}` |
| `select` | Returns the ids that match an expression | **`kind`**, **`where`** | [Asking the mesh](asking-the-mesh.md), `help {"tool":"select"}` |
| `section` | Cuts with a plane and measures the cut's loops, area and length, changing nothing | **`point`**, **`normal`** | [Asking the mesh](asking-the-mesh.md) |
| `measure` | Measures distance, gap along an axis, overlap or clearance between parts, in metres, with the surface points, changing nothing | **`kind`**, **`a`**, `b`, `axis` | [Asking the mesh](asking-the-mesh.md#measuring), `help {"tool":"measure"}` |
| `cast_ray` | Lists what a ray through the model hits, nearest first, changing nothing | **`origin`**, **`direction`**, `reach`, `ignore` | [Asking the mesh](asking-the-mesh.md#measuring), `help {"tool":"cast_ray"}` |
| `render` | Draws the model offscreen in a look (`mode`), view or sheet | `view`, `views`, `mode`, `labels`, `highlight`, `size`, `meshes`, `pose`, `clip`, `time`, `targets`, `bones`, `weights`, `part`, `level`, `lod`, `compare`, `image`, `layer`, `show`, `output` | [Asking the mesh](asking-the-mesh.md), [LODs and collision](parts.md#lods-and-collision) for `lod`/`compare`, [Materials: Layers](materials.md#layers) for `layer`/`show` and the layer `image`, `help {"tool":"render"}` |
| `render_glb` | Draws an exported `.glb` as the game loads it | **`path`**, `clip`, `time`, `targets`, `view`, `size`, `output` | [Characters](characters.md), [LODs and collision](parts.md#lods-and-collision) |
| `help` | Serves the reference cut from a description, and topics | `tool`, `topic` | `help {}` |

### Groups, colours and shading

| Tool | What it does | Key arguments | More |
|---|---|---|---|
| `define_group` | Names a set of faces | **`name`**, **`faces`** | [Meshes, colours and surfaces](meshes-colours-and-surfaces.md) |
| `set_colour` | Colours faces or a group, sRGB hex | **`colour`**, `faces`, `group` | [Meshes, colours and surfaces](meshes-colours-and-surfaces.md) |
| `set_shading` | Makes a mesh `flat` or `smooth` | **`shading`** | [Meshes, colours and surfaces](meshes-colours-and-surfaces.md) |
| `mark_edges` | Marks edges hard (a crease) or as a UV seam | **`edges`**, `hard`, `seam` | [UVs](uvs.md) |

### UVs

| Tool | What it does | Key arguments | More |
|---|---|---|---|
| `set_uvs` | Gives faces UVs by coordinates, or clears them | `faces`, `clear` | [UVs](uvs.md) |
| `project_uvs` | Projects faces planar, box or cylindrical | **`method`**, `faces`, `into`, `view`, `axis` | [UVs](uvs.md) |
| `unwrap` | Cuts at seams, flattens and packs islands | `faces`, `into`, `margin` | [UVs](uvs.md), `help {"tool":"unwrap"}` |
| `pack_uvs` | Packs the UV islands of several meshes into one shared tile | **`meshes`**, `size`, `gutter`, `into`, `density`, `rotate`, `share` | [UVs](uvs.md), `help {"tool":"pack_uvs"}` |

### Materials and bakes

| Tool | What it does | Key arguments | More |
|---|---|---|---|
| `define_material` | Defines a named PBR material, with PNG or graph textures | **`name`**, `base_colour`, `metallic`, `roughness`, `emissive`, the five `*_texture` slots (a graph slot takes `parameters`) | [Materials](materials.md), `help {"tool":"define_material"}` |
| `set_material` | Puts a material on faces or a group | **`material`**, `faces`, `group` | [Materials](materials.md) |
| `use_entry` | Points faces, or a part instance's atlas faces, at an entry of their material's atlas by name; their UVs are mapped into its cell when drawn and exported | **`entry`**, `faces`, `group`, `part`, `mesh` | [Materials](materials.md#one-texture-many-labels), [Parts](parts.md#one-key-many-legends), `help {"tool":"use_entry"}` |
| `define_layer` | Adds a layer to a material's stack, or replaces the layer of that name | **`material`**, **`name`**, **`mask`**, `index`, the six channels (a graph channel takes `parameters`), `mode`, `opacity` | [Materials](materials.md), `help {"tool":"define_layer"}` |
| `move_layer` | Moves a layer to another place in the stack | **`material`**, **`name`**, **`index`** | [Materials](materials.md) |
| `delete_layer` | Removes a layer and its face masks | **`material`**, **`name`** | [Materials](materials.md) |
| `bake` | Writes PNG maps of a mesh in its UV layout | `maps`, `size`, `folder`, `surface`, `occlusion`, `curvature`, `bevel` | [Baked maps](baking.md), `help {"tool":"bake"}` |

### Parts and levels

| Tool | What it does | Key arguments | More |
|---|---|---|---|
| `define_part` | Places a part, or makes an empty part or an instance | **`part`**, `parent`, `translation`, `rotation`, `scale`, `instance_of`, `moves`, `keep`, `uv_offset`, `envelope` | [Parts and levels](parts.md), `help {"tool":"define_part"}` |
| `get_parts` | Reads the part tree back, with each LOD's triangles against its budget and each collision part's points and convexity | | [Parts and levels](parts.md) |
| `keep_level` | Keeps the parts' geometry as a numbered level | **`level`**, `parts` | [Parts and levels](parts.md) |
| `define_lod` | Defines an LOD, a cut through the part tree with a triangle budget | **`lod`**, `budget`, `cuts` | [LODs and collision](parts.md#lods-and-collision), `help {"tool":"define_lod"}` |
| `delete_lod` | Removes the highest LOD | **`lod`** | [LODs and collision](parts.md#lods-and-collision) |
| `set_collision` | Marks the kept level the collision mesh is made from, or clears it | **`level`** | [LODs and collision](parts.md#lods-and-collision) |
| `relate` | Declares, or replaces, a named relationship between parts | **`name`**, **`kind`**, **`a`**, `on`, `b`, `axis`, `axes`, `at`, `min`, `tolerance` | [Parts and levels](parts.md#relationships), `help {"tool":"relate"}` |
| `unrelate` | Drops a relationship by name | **`name`** | [Parts and levels](parts.md#relationships), `help {"tool":"unrelate"}` |

### Characters and morph targets

| Tool | What it does | Key arguments | More |
|---|---|---|---|
| `define_skeleton` | Sets every bone, replacing the skeleton | **`bones`** | [Characters](characters.md) |
| `get_skeleton` | Reads the bones back | | [Characters](characters.md) |
| `weigh` | Weights a mesh by distance to the bones | `bones`, `replace` | [Characters](characters.md) |
| `set_weights` | Sets bone weights of vertices or a group by hand | **`weights`**, `vertices`, `group` | [Characters](characters.md) |
| `get_weights` | Reads weights back, and lists unweighted vertices | `vertices`, `bone` | [Characters](characters.md) |
| `define_clip` | Makes a named clip from keys per bone | **`name`**, **`duration`**, **`channels`**, `loop` | [Characters](characters.md) |
| `get_clips` | Reads clips back | `name` | [Characters](characters.md) |
| `delete_clip` | Deletes a clip | **`name`** | [Characters](characters.md) |
| `define_target` | Gives a mesh a named morph target | **`name`**, `positions`, `file`, `file_mesh` | [Morph targets](morph-targets.md) |
| `delete_target` | Removes a morph target | **`name`** | [Morph targets](morph-targets.md) |

### Files and scripts

| Tool | What it does | Key arguments | More |
|---|---|---|---|
| `save` | Writes the model to a `.carve` file | **`path`** | [Modelling](modelling.md), `help {"tool":"save"}` |
| `open` | Reads a `.carve` file, the whole model or one mesh | **`path`**, `mesh`, `drop_targets` | [Modelling](modelling.md), `help {"tool":"open"}`, `help {"topic":"warnings"}` |
| `export` | Writes a `.glb` for the game: `model`, `clips`, `piece` or `scene`, with the model's LODs as `<node>_LODn` nodes and its collision level as `<file>_collision.glb` | **`path`**, `overwrite`, `mode`, `meshes`, `allow_unweighted`, `limits`, `write_limits` | [Modelling](modelling.md), [LODs and collision](parts.md#lods-and-collision), [Characters](characters.md), `help {"tool":"export"}`, `help {"topic":"warnings"}` |
| `save_script` | Writes the session's calls as a `.carvescript` | **`path`** | [Scripts](scripts.md), `help {"topic":"scripts"}` |
| `run_script` | Runs a `.carvescript` as one undo step | **`path`** or **`source`**, `params` | [Scripts](scripts.md), `help {"topic":"scripts"}` |
| `detach` | Cuts generated meshes loose from their script | **`meshes`** | [Scripts](scripts.md) |

## patina

| Tool | What it does | Key arguments | More |
|---|---|---|---|
| `define_graph` | Replaces the open graph with a whole `.texgraph` body | **`graph`** | [patina](patina/README.md) |
| `nodes` | Lists the node types, each with a worked example | `type` | [Nodes](patina/nodes.md) |
| `edit_graph` | Edits the open graph by a list of operations, all or nothing | **`operations`** | [patina](patina/README.md) |
| `get_graph` | Reads the open graph back, with its faults, notes and parameters | | [patina](patina/README.md) |
| `save` | Writes the open graph to a `.texgraph` file | **`path`** | [patina](patina/README.md) |
| `open` | Replaces the open graph with a `.texgraph` file's | **`path`** | [patina](patina/README.md) |
| `push_snapshot` | Copies the open graph onto the snapshot stack | `label` | [patina](patina/README.md) |
| `pop_snapshot` | Restores the graph on top of the stack | | [patina](patina/README.md) |
| `export` | Writes the outputs as PNGs for carve's texture slots | **`folder`**, `size`, `outputs`, `parameters` | [Outputs and export](patina/outputs.md) |
| `swatch` | Shows the outputs as a sheet, flat, tiled, sphere or cube | `view`, `output`, `size`, `angle`, `tiling`, `parameters` | [Swatch](patina/swatch.md) |
| `check` | Measures the outputs, or PNG files, against five rules | `size`, `parameters`, `files` | [Check](patina/check.md) |
