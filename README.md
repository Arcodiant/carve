# Carve

Carve is a 3D modelling tool for Claude agents, served over MCP. An agent
defines a mesh by coordinates and looks at it through offscreen renders.

## Use

Add this to the `.mcp.json` of the project whose agent should model (change the
path to where this repo is checked out):

```json
{
  "mcpServers": {
    "carve": {
      "command": "dotnet",
      "args": ["run", "--project", "C:/path/to/carve/src/Carve.Server", "--no-launch-profile"]
    }
  }
}
```

It needs the [.NET 10 SDK](https://dotnet.microsoft.com/download) and a Vulkan
device (a GPU with a current driver). Every package, including the
[Empyrean](https://www.nuget.org/packages/Arcodiant.Empyrean) engine, comes from
nuget.org, so the first `dotnet run` restores everything. There is no window;
every look is an offscreen render. If no device is found the server stays up
and the `render` tool says so.

Each tool's description is complete enough to use the tool and stays under
Claude Code's cut of a tool description (4,096 characters; carve holds each to
3,686). What does not fit is in the `help` tool: `help {"tool":"render"}` gives
render's full reference (every look, caption and error), and likewise `export`
(what is written, the limits file), `bake`, `check`, `save`, `open` (the .carve
format and the part tree), `select` (every error), `define_material` and
`get_mesh` (where ids come from, the worked examples), `unwrap` and `displace`
(the result fields, every error); `help {}` lists the eleven entries and the topics. `help {"topic":"warnings"}` gives every warning, its fix, how
warnings are grouped and the verbosity levels. A description ends with `More: help ...` when it
has one.

## Build and test

```
dotnet build Carve.slnx
dotnet test tests/Carve.Core.Tests --filter "Tier!=regression"
dotnet test tests/Carve.Server.Tests --filter "Tier!=regression"
```

The version comes from the `vX.Y.Z` git tags (MinVer): a tagged commit is `X.Y.Z`, a later one
`X.Y.(Z+1)-alpha.0.N`. A clone without the tags builds as `0.0.0-alpha.0`; fetch them.

At start, carve and patina each read the repo's tags on GitHub once, in the background
(`GET https://api.github.com/repos/Arcodiant/carve/tags?per_page=100`, unauthenticated, 3 s timeout).
When a `vX.Y.Z` tag is newer than the running version, the next tool result that is not
an error carries one extra line saying so, and carve's `help {}` ends with it. A failed
check says nothing to the agent and leaves a line in the log. `UpdateCheck=false` (the
environment variable, or `--UpdateCheck false`) turns the check off; the tests and the
scenario scripts run with it off.

Those two suites need no GPU and are what CI runs. `tests.json` lists every
suite, its tier, its command and the files it reads, and `cairn test list` prints
them with the device each needs and about how long it takes. By tier:

- unit, no GPU: `core-unit` and `server-unit` (the two above), `graphs-unit` (the
  graph library), `patina-unit` (patina's graphs and its server) and
  `weathering-unit` (the weathering acceptance project's round-free fact).
- regression, no GPU: `graphs-regression` and `patina-regression`.
- regression, on a Vulkan device: `server-regression`, `viewer-cube`, and the
  scenarios under `scenarios/`, each a run through the real server:
  `scenario-cube`, `-sky`, `-rig`, `-crate`, `-uvs`, `-shed`, `-export`,
  `-character`, `-soft`, `-materials`, `-planks`, `-cuts`, `-parts`, `-morph`,
  `-gatehouse`, `-orcward`, `-bakes`, `-weathered` and `-weathered-sizes` on
  carve, and `scenario-patina`,
  `scenario-patina-library-1` and `scenario-patina-library-2` on patina.

`scripts/verify.ps1` builds, runs every test project and the cube scenario.

## From an empty file to a game

The same `.mcp.json` entry above is all the setup. The calls, in order, with
the paths relative to the folder carve was started in (its working directory):

1. `define_mesh` the cube (the example in its description), then edit it with
   `move` and `extrude`.
2. `save` with `{"path":"crate.carve"}`. This writes `crate.carve`, the file to
   keep working in: the polygons and their ids exactly, not the undo history.
   Missing folders are created, and a file already there is replaced (the result
   says so).
3. In a later session, `open` with `{"path":"crate.carve"}`. It replaces the
   current mesh in one step (`undo` takes it back to the mesh before it; the first mesh a process has cannot be undone, so undo straight after an `open` that gave the process its first mesh is an error, while a process that had a mesh before it can undo it; only the last 100 changes are kept), and the ids from before
   the save still name the same vertices and faces. Carve remembers no current
   file, so the path is given every time. A path that is not there is an error
   that names the full path and lists the `.carve` files in that folder.
4. `export` with `{"path":"C:/path/to/game/Content/models/crate.glb"}`. The
   `.glb` is only for the game; it keeps triangles, not faces, so edit the
   `.carve` file and export again, adding `"overwrite":true`: export never
   replaces a file without it.
5. The game loads it with one line:

   ```csharp
   models.LoadModel(new ContentPath("models/crate.glb"))
   ```

The tool descriptions carry the same sequence, so an agent that has only the
tool list can follow it.

`clear` empties the model (meshes, parts, materials, skeleton, clips) as one
step, which `undo` takes back. For the session, carve keeps every call that
made an undo step, with its arguments as sent, for `save_script`: `undo` takes
the call back out, and `clear` or a whole-model `open` starts the list again.
`save` leaves it alone and the `.carve` file never holds it.

`save_script` writes that list as a `.carvescript` file, one statement per call, that a person or an agent can read and edit; `help {"topic":"scripts"}` gives the format. A file a call read (`open`'s path, a texture, a graph, a script `run_script` ran) is written as a path relative to the script, and one with no such path (another drive) refuses the save. A `run_script` call is one statement, `run_script(path: ..., params: {...})`, not the statements it ran; if that script has changed or gone since the run, `save_script` warns, naming it, since a replay will not match until it is put back. When the model holds meshes no script run made, the file may end with a `detach` line naming them, so that a run of it records only what the session recorded. Ids are as the calls gave them, so an edit that changes the topology shifts the ids a later line names. The worked call, on `define_mesh`'s unit cube and then `extrude` `{"mesh":"mesh","faces":[1],"distance":0.5}`, is `save_script` `{"path":"cube.carvescript"}`, which writes:

```
define_mesh(
  vertices: [
    [0, 0, 0],
    [1, 0, 0],
    [1, 1, 0],
    [0, 1, 0],
    [0, 0, 1],
    [1, 0, 1],
    [1, 1, 1],
    [0, 1, 1]
  ],
  faces: [
    [0, 3, 2, 1],
    [4, 5, 6, 7],
    [0, 1, 5, 4],
    [3, 7, 6, 2],
    [0, 4, 7, 3],
    [1, 2, 6, 5]
  ]
)
extrude(mesh: "mesh", faces: [1], distance: 0.5)
detach(meshes: ["mesh"])
```

`samples/gatehouse.carvescript` is the gatehouse scenario's session as such a script: 15 statements, 43 lines, from the slab to the bridge of the window loops and the `detach` of its hand-made mesh; `clear` then `run_script` of it saves `samples/gatehouse.carve` byte for byte.

`run_script` runs such a file on the current model: each statement is a call of its tool, with the same checks, and a relative file argument resolves against the script's folder. It is all or nothing and one undo step: a statement its tool refuses is a tool error naming its line, the tool and the tool's message, and leaves the model, undo history and the list of calls as they were. Tools that change nothing (`save`, `export`, `render`, the queries) and `undo` are refused as statements, before anything runs. The list of calls gets the one `run_script` call, its path and params as given, so `save_script` afterwards writes that line; a script with a `clear()` or a whole-model `open` in it starts the list again at it. The worked call, on an empty model with `slab.carvescript` holding

```
define_mesh(vertices: [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0]], faces: [[0, 1, 2, 3]])
extrude(faces: [0], distance: 0.5)
```

is `run_script` `{"path":"slab.carvescript"}`, which returns `{"statements":2,"meshes":[{"name":"mesh","vertices":8,"faces":5,"edges":12,"closed":false,"bounds":{"min":[0,0,0],"max":[1,1,0.5]},"warnings":[...]}]}`.

A script is also a small language (`help {"topic":"scripts"}` is its reference): `param steps = 8` declares a value the call's `params` object may override (`run_script` `{"path":"stairs.carvescript","params":{"steps":12}}`), `let` names a value or a tool's full result, `fn` defines a function of its arguments, `for i in 0..n { ... }` and `if`/`else` steer, `#` starts a comment, and built-ins such as `str`, `sqrt`, `sin`, `min` and `len` compute. A run may take at most 250,000 faces in the meshes it creates and 1,000,000 steps, and may build no string past 1,000,000 characters and no list past 1,000,000 items (the person's ruling, 2026-11-29), nor give a tool more than 100,000,000 characters of JSON (enough for any mesh those caps allow, the person's ruling, 2026-11-30) or 64 deep. A `run_script` statement runs another script, its path from the calling script's folder, nested up to 8 deep; a cycle is refused naming the chain, and the whole run shares the budgets and is still one undo step. `samples/stairs.carvescript` is the worked example: one solid block per step, meshes `step1` to `step8` by default. `samples/stairs.carve` is that script run, beside a hand-made `landing`, as the staircase scenario saves it.

Every run records in the model (and in a saved `.carve`) its script's path and SHA-256, its params and the meshes it made, so running a script again replaces only what it made: running `stairs.carvescript` at 12 steps on a model that holds its 8 steps and a hand-made `landing` gives twelve steps and leaves the landing as it was, and at 4 steps removes `step5` to `step12`. A statement that changes or deletes a mesh the script did not make is refused, naming the line and the owner (`line 12: define_mesh: 'post_3' was made by hand, not by this script`). A step edited by hand since the run is still replaced, and the result warns that the edits were lost; `undo` takes the whole rerun back. `detach` `{"meshes":["step3"]}` cuts a mesh loose from its script, so it is hand-made from then on and a rerun that would make it again is refused. `delete_mesh` `{"mesh":"post_3"}` removes one whole mesh, one undo step and a statement a script may run: an agent clears a hand-made old attempt out of a script's way with it before the run; it refuses an unknown mesh and one a part uses (naming the part), inside a run one the script may not change, and drops a generated mesh from its run's record. A whole-model `open` adds `out_of_date` naming each recorded script that is missing or has changed since its run, with its meshes; it reruns nothing.

The loop this is for: explore with calls and renders, `save_script` to keep the steps, edit the script (from the end, since ids are literal), then `clear` and `run_script` it to rebuild the model in one step.

## Asking the mesh

An agent can question a mesh instead of reading every id out of `get_mesh`.

- `get_mesh` reads a large mesh in parts. `include` names the sections to answer, by the answer's own keys (`vertices`, `faces`, `edges`, `colours`, `groups`, `materials`, `face_materials`, `uvs`, `seams`, `targets`); `closed`, `bounds`, `warnings`, `parent` and `world` are always answered. `faces` (face ids or a group's name) narrows the per-face sections to those faces, and vertices and edges to the ones those faces use. On the wrench, whose whole answer is about 53,000 characters, `{"include":["groups"]}` then `{"faces":"steel","include":["faces","vertices"]}` each answer under 25,000; ask a few sections of one group at a time, since a group with every section, or every face with its uvs, can still pass that. With neither, `get_mesh` answers the whole mesh as before. `help {"tool":"get_mesh"}` gives its worked examples on the cube.

- `check` (no arguments) lists what is wrong: inside-out shells, coincident or unused vertices, duplicate faces, open edges (holes), flipped or non-manifold edges, bent faces, each with the element ids.
- `select` takes a `kind` (`vertices`, `edges` or `faces`) and a `where`, and returns the ids. `where` is comparisons on a property (`y > 3.55`, `min.y >= 3.6`, `length < 0.2`) or a flag (`open`, `unattached`, `non_planar`), joined by `and`, `or`, `not` and brackets; `all` and `none` also work. For example `edges` where `open`, or `faces` where `normal.y > 0.9`.
- The server keeps no selection: pass the ids of a `select` result to `move` or `extrude` yourself, and ask again after an edit.
- `render` with `labels` (`vertices`, `faces`, `both`) draws the ids on the image, and `highlight` marks named elements. With `views` (a list of the axis views `+x`, `-x`, `+y`, `-y`, `+z`, `-z`, or `front`, `back` and the rest) it returns one contact sheet, e.g. `{"views":["+x","-x","+y","-y","+z","-z"],"labels":"faces","mode":"normals"}`. `mode` also takes `wireframe`.

`samples/leaky-shed.carve` is a broken shed to try them on.

## Dense meshes

A mesh of thousands of faces can have hundreds of warnings of one kind, so every
tool's result says each kind once past three. One to three warnings of a kind are
listed one per line, each naming its element; four or more are one line, where
the kind's first warning would stand: the count, the worst case where the kind
measures one, three samples by lowest id, and the `select` query that names them
all:

```
252 faces are not planar: worst faces[10], 6.03E-05 off its plane (limit 1.07E-05); e.g. faces[0], faces[1], faces[2]; select faces where non_planar names them
798 edges belong to only one face: e.g. edges[0-1], edges[0-9], edges[1-2]; select edges where open names them
```

Every warning, its fix and these rules are in `help {"topic":"warnings"}`.

`select` names every element of a kind: `faces where non_planar`, `edges where
open`, `edges where nonmanifold`, `vertices where unattached`.

On a smooth-shaded mesh (`set_shading`), which a subdivided cage is, a not-planar face is not a warning: `check` gives one note with the count and the worst case ("...; expected on a smooth mesh, which export triangulates"), every other tool says nothing, and `ok` can be true. `select faces where non_planar` names every one either way, and a flat mesh warns as above.

`define_mesh`, `primitive`, `move`, `rotate`, `scale`, `mirror`, `extrude`, `delete`, `merge_faces`, `bridge`, `plane_cut`,
`loop_cut`, `knife`, `subdivide`, `tessellate`, `displace`, `undo`, `clear`, `save_script`, `run_script`, `open`, `check` and `export` take
`verbosity`:

```
verbosity: "silent"     {"ok":true}: no counts, no ids, no warnings; the change is made all the same
verbosity: "summary"    the result as above, each kind of four or more on one line (the default)
verbosity: "full"       the same, with every warning one per line, and `moved` (`displace`, `move`, `rotate`, `scale`), `split` and each of its `pieces` (`tessellate`) as the whole list, not `{count, first}` with the first 10
```

`check` at `silent` answers its own `ok` (`{"ok":false}` on a broken mesh), and
`export` answers the same JSON although its result is otherwise a line of text. A
tool error is returned whole at every level, and any other value is a tool error.

The tools that change the model or write a file take it too, on the same three
levels: `define_part`, `keep_level`, `define_group`, `set_colour`,
`define_material`, `set_material`, `set_shading`, `mark_edges`, `set_uvs`,
`project_uvs`, `define_skeleton`, `set_weights`, `weigh`, `define_clip`,
`delete_clip`, `define_target`, `delete_target`, `detach`, `delete_mesh`, `save`, `bake`
and `displace`.
At `silent` each answers `{"ok":true}` with the change made (the file written, for
`save` and `bake`); `summary` is the result as it was, and `full` the same, since
none of these but `displace` shortens a list of warnings; `displace` groups its
mesh report at `summary`, and its `full` lists every warning. The tools that only read (`get_mesh`,
`get_parts`, `get_skeleton`, `get_weights`, `get_clips`, `select`, `render`,
`render_glb`, `help`) take none.

`unwrap` takes `verbosity` too, and answers a summary, not every island: the
count (`islands`, with `single_face_islands`), `fill`, `scale`, the worst
`stretch` named by its island's lowest face, the `flipped` total and `largest`,
the five largest islands by face count. `full` adds `all`, every island.

Measured through the real `carve` on fps-arms' cage and tool sources
(`DenseRunProcessTests`), characters of the result text at `summary`, the
default; every result is within the 2,000-character budget, and at `silent` each
is `{"ok":true}` (`check` its own `ok`):

| Call | Characters | Planning (`main`) |
|---|---|---|
| `open` the cage | 248 | 1,156 |
| `check` the cage | 730 | 1,434 |
| `export`, skinned: now after two subdivides and a move, at planning the 590-face cage | 1,039 | 2,038 |
| `subdivide`, once then twice | 319, 332 | 373, 386 |
| `check` after two (reads `ok: true`) | 766 | 1,467 |
| `delete` 200 faces (798 open edges) | 1,119 | 41,310 |
| `check` after it | 873 | |
| `check` after `project_uvs box` (280 overlapping pairs) | 849 | 43,700 |
| `unwrap` wrench, cutter, toolkit, scanner | 787, 794, 790, 786 | 4,778, 11,371, 16,086, 8,089 |

`verbosity: "full"` lists every warning (40,389 characters for the 798 open
edges); the exported cage holds 18,976 triangles.

## Cutting

Each of these edits the mesh in place and appends new ids at the end; each example is on a fresh `define_mesh` unit cube unless it says otherwise. A cut is refused, with the point and its distance, when a knife point is off the surface.

- `plane_cut` slices through a plane; with `keep` it keeps one side and caps it (the default, `both`, only splits): `{"point":[0,0.5,0],"normal":[0,1,0],"keep":"below"}`. Two cuts with tilted normals make a gable.
- `loop_cut` runs a ring of new edges round a band of faces, from one edge, at fractions along it: `{"edge":[0,3],"at":[0.5]}`.
- `knife` draws a path on a face, splitting it; a closed path cuts out a piece with its own id: `{"points":[[0.25,0.25,1],[0.75,0.25,1],[0.75,0.75,1],[0.25,0.75,1]],"closed":true}`.
- `merge_faces` joins connected faces into one, a non-planar result being a warning; after the `loop_cut` above, this puts the front's two halves back together, faces 1 and 7, into face 1: `{"faces":[1,7]}`.
- `delete` removes faces or vertices; their ids stay as `null` (tombstones) in `get_mesh`: `{"faces":[3]}`.
- `rotate` turns vertices, edges or faces, picked as `move` picks them, about an `axis` (`"x"`, `"y"`, `"z"` or a direction `[x, y, z]`) by an `angle` in degrees, right-handed, about a `pivot` (by default the centre of the bounds of what moves); a quarter turn about x, y or z is exact. Only positions change, so every id is kept. This turns the top face 45 degrees about its own centre: `{"faces":[3],"axis":"y","angle":45}`.
- `scale` scales them the same way, by one factor or `[sx, sy, sz]`, each above 0 (to flip, use `mirror`). This stretches the cube to 2 m along x, keeping the corner at the origin: `{"faces":[0,1,2,3,4,5],"by":[2,1,1],"pivot":[0,0,0]}`. Both keep a morph target's deltas as they are, as `move` does; `"transform_targets":true` turns or scales the moved vertices' deltas with them.
- `move`, `rotate` and `scale` take `symmetric`, `"x"`, `"y"` or `"z"`: each listed vertex's mirror partner across that plane through the mesh's own origin (found by position, within 1e-5 m) is edited too, mirrored; the + side leads, so listing either side or both gives the same result, a vertex on the plane stays on it, and a vertex with no partner (or two) is refused by id. `moved` lists the partners. `extrude` is not covered: extrude, then `mirror`. On a box centred on the origin (`primitive` box), `{"faces":[5],"by":[0.2,0,0],"symmetric":"x"}` moves the +x face out 0.2 and the -x face out 0.2 the other way.
- `bridge` joins two open loops of vertices with a band of faces, which closes an opening left by `delete`; on `bridge`'s own example, two unit squares facing each other, this makes a box: `{"loops":[[0,1,2,3],[4,5,6,7]]}`.
- `mirror` copies faces across an axis plane (`axis` `"x"`, `"y"` or `"z"`, `at` the plane's place, default 0, optional `faces`), welding the vertices on the plane and facing the copies outward; new ids are appended in source order and `welded` lists the reused vertices. After `delete {"faces":[4]}` (the cube's x = 0 face), `{"axis":"x"}` makes a closed 2 x 1 x 1 box of 12 vertices and 10 faces. UVs follow their corners but wind the other way, so `check` reports them flipped until `unwrap`. Meshes with weights or morph targets are refused.

A window through a wall is `knife` on the front and the back, `delete` of both pieces, then `bridge` of the two loops. `samples/gatehouse.carve` is a wall built by cuts alone: a cornice, a gable, a door and a see-through window.

`samples/wheel.carve` and `samples/barrel-turned.carve` are built from a cylinder by these edits alone (scenario-shapes runs the calls and holds the files equal by content to them). The wheel, a 16-sided rim of radius 0.35, 0.12 wide along x with a hub boss, is seven calls on an empty model:

1. `primitive` `{"kind":"cylinder","name":"Wheel","radius":0.35,"height":0.06,"segments":16}`: 32 vertices, 18 faces.
2. `rotate` `{"mesh":"Wheel","faces":[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17],"axis":"z","angle":90,"pivot":[0,0,0]}`: the axis is now x.
3. `move` `{"mesh":"Wheel","vertices":[0,1,...,31],"by":[0.03,0,0]}` (every id from 0 to 31 written out): the half spans x 0 to 0.06.
4. `delete` `{"mesh":"Wheel","faces":[17]}`: the cap at x = 0 goes, 32 vertices, 17 faces.
5. `extrude` `{"mesh":"Wheel","faces":[16],"distance":0.04,"inset":0.22}`: the hub boss, 48 vertices, 33 faces.
6. `mirror` `{"mesh":"Wheel","axis":"x"}`: the other half, the 16 vertices on the plane welded, 80 vertices, 66 faces, closed.
7. `unwrap` `{"mesh":"Wheel"}`; `check` then has no warnings.

The barrel is a `primitive` cylinder (radius 0.36, height 1, 16 segments, `rings` 4: 80 vertices, 66 faces), `scale` of ring 2's vertices 32 to 47 by `[1.17,1,1.17]`, `scale` of ring 1's vertices 16 to 31 by `[1.06,1,1.06]` with `"symmetric":"y"` so ring 3 follows, then `unwrap`.

## Several meshes, colours and smooth surfaces

A model holds named meshes. `define_mesh` with a `name` adds a mesh, or replaces the one of that name. Once there is more than one, the other tools take `mesh` to say which to work on, and `render` draws them all together. `define_mesh`'s own description builds a crate and a lid this way.

- `primitive` makes a `box`, `cylinder`, `cone` or `sphere` from a generator instead of typed coordinates, under a `name` as `define_mesh` does, with seams marked and UVs unwrapped, and answers what `define_mesh` answers: `{"kind":"cylinder","name":"post","radius":0.2,"height":2,"segments":8,"rings":2,"centre":[0,1,0]}`. Axis +Y, centred on `centre`; `size` is the box's only own argument, `radius`, `height`, `segments` and `rings` the others'. Its description gives each kind's id order, and a part named `name` is filled as `define_mesh` fills it.
- `define_group` names a set of faces so that later calls can treat them as one: `{"name":"sides","faces":[0,1,4,5]}` (on the unit cube, its -Z, +Z, -X and +X faces). A face may be in several groups, and an extrude's walls join their face's groups.
- `set_colour` colours faces, or a group, with sRGB hex: `{"colour":"#C8503C","faces":[0,1]}`. Export writes one matte material per colour.
- `set_shading` makes a mesh `smooth` (or `flat`, the default): `{"shading":"smooth"}`. Under smooth, `mark_edges` keeps chosen edges creased: `{"edges":[[0,1]],"hard":true}`.
- `subdivide` rounds a mesh off by Catmull-Clark, 1 to 3 levels: `{"levels":1}`. Every id stays, new ones are appended, and hard edges stay sharp.
- `tessellate` cuts faces into flat triangles no edge longer than `max_edge`, ready to displace without changing the shape: `{"max_edge":0.75,"group":"wear"}`. `faces` or `group` picks them (neither is every face); no existing vertex moves, holes stay holes, and a bordering face gains the new edge points in its loop, so the mesh stays closed.
- `displace` roughens a mesh in its geometry: each vertex moves along its normal by `amount` x (h - `midlevel`), h read from a patina graph's greyscale output at the vertex's UVs (`{"source":{"graph":"rock.texgraph","output":"height"},"amount":0.1}`) or from seeded 3D noise at its position (`{"source":{"noise":{"seed":7,"scale":0.35,"octaves":5}},"amount":0.6}`). `axis` moves along one direction instead (terrain), and `vertices`, `faces` or `group` displace part of the mesh; `pin_border` (with `faces` or `group`) keeps every vertex also on a face outside them where it is, so a worn patch has a crisp edge and the faces round it stay flat. Only positions change. A graph with mesh nodes (`mesh_curvature`, `mesh_occlusion`, `mesh_mask`, `mesh_position`, as in `samples/graphs/weathered-iron.texgraph`'s `wear`) is evaluated on the mesh being displaced as it is before any vertex moves, so wear found on its edges raises or sinks them. `help {"tool":"displace"}` gives the result fields and every error. `samples/boulder.carve` is the cube subdivided 3 levels, displaced by that noise and set smooth; `samples/boulder.png` is its front frame from scenario-cuts.

`render` and `export` draw the same normals, so a smooth mesh looks the same in the game.

## Parts and levels

The meshes of a model are the parts of a part tree, which places them as the game will. A named mesh is a top-level part at the origin until it is placed. `samples/rover.carve` is one: a chassis with a cab, a mast carrying a lamp, and four wheels under two empty axle parts, three of them instances of `Wheel_FL`. The examples are on it (`open` it first).

- `define_part` places a part, or makes one with no geometry of its own: an empty part (a pivot or a group, such as an axle) or an instance, which shows the geometry of the part it is `instance_of`. It takes `parent`, `translation`, `rotation` (a unit quaternion), `scale`, `envelope` and `moves`, and on a part that exists it changes only what is given. This turns the mast an eighth of a turn about +Y: `{"part":"Mast","rotation":[0,0.38268343,0,0.92387953]}`. Edits take `mesh` with a part's name and work in the part's own space, so placing a part never changes its ids.
- `get_parts` reads the tree back: each part's placement, vertex and face counts, kept levels, bounds in its own space and in the model, and warnings. An `envelope` is the box a part and everything under it should stay inside; leaving it is a warning in `get_parts` and `check`, never a refusal.
- `keep_level` keeps the parts' geometry as a numbered level, so a blockout (level 0) stays while the parts are refined: `{"level":1}`. Edits change only the live geometry. `get_mesh` with `level` reads a level back, and `render` with `level` draws each part at its newest kept level at or below it: `{"level":0}`.
- `render` with `part` draws that part and the parts under it, each where it is placed: `{"part":"Mast"}`.
- `export` keeps a glTF node only for a part marked `moves`: the static parts are merged into the root node, each moving part is a child node under its nearest moving ancestor, and moving instances share one glTF mesh. `export`'s description works through the rover.

## UVs

A face's UVs are one `[u, v]` per corner. They run as in glTF: (0, 0) is the texture's top-left, and v runs down. Every edit, `undo` and the `.carve` file carry them.

- `set_uvs` gives faces UVs by coordinates. On the unit cube this maps face 0 (corners `[0,3,2,1]`) to the whole texture: `{"faces":[{"face":0,"uv":[[0,0],[0,1],[1,1],[1,0]]}]}`.
- `project_uvs` projects faces: `planar` (one side of a thing), `box` (crates, rooms) or `cylindrical` (barrels, posts): `{"method":"box"}`, or `{"method":"planar","view":"+y","faces":[3],"into":[0,0,0.5,1]}` for the top into the left half.
- `unwrap` cuts the faces at their seams, flattens each island and packs them: `{}`. Mark the seams first with `mark_edges` and `seam`: `{"edges":[[0,3]],"seam":true}`. Each island must lie flat, so a closed box needs enough seams to unfold, and a cylinder needs one down its side and one round each rim. `unwrap` answers the island count, the worst stretch and its five largest islands (`verbosity: "full"` adds every island); its description works through a barrel.
- `render` with `mode` `checker` draws a checker at each face's UVs, with unmapped faces magenta. `mode` `uvs` draws the layout flat, with seams in yellow.
- `check` warns of unmapped, flipped, zero-area and overlapping UV faces.

`samples/barrel.carve` is the seamed, unwrapped barrel.

## Materials and textures

A material is a named PBR look shared by the whole model; any mesh's faces may use it. A face has either a colour or a material, and setting one clears the other.

1. Give the faces UVs (above): `project_uvs` `{"method":"box","faces":[1,3]}`, the unit cube's front and top.
2. `define_material` with `base_colour`, `metallic`, `roughness`, `emissive`, `occlusion`, `double_sided` and up to five PNG textures (`base_colour_texture`, `metallic_roughness_texture`, `normal_texture`, `emissive_texture`, `occlusion_texture`): `{"name":"crate","roughness":0.8,"base_colour_texture":"textures/crate.png"}`. Anything left out takes its default, so a bare name is matte white.
3. `set_material` puts it on faces or a group: `{"material":"crate","faces":[1,3]}`.

Any texture slot may instead name a texture graph's output, `{"graph":"graphs/iron.texgraph","output":"base_colour","size":1024}` (`size` a power of two from 64 to 4096, default the graph's own). `define_material` and `get_mesh` answer a graph slot as `{graph, output, size, reads_mesh}`: `reads_mesh` is true when the graph reads the mesh (a mesh node in it or a nested file), so each mesh that wears it bakes its own, false when it does not, and null when the graph file cannot be read now. A graph is read again at every render and export, where a PNG is read once; a model with one is saved as `.carve` version 10. `render` draws a graph material, evaluated on each mesh's UVs and bakes and kept until the graph files, the mesh or its UVs change; `export` bakes each graph slot from the graph files as they are then and writes it into the `.glb` as an ordinary PNG (a material that reads the mesh and is used by several meshes is written once per mesh, `<material>@<mesh>`), so the game loads it with no knowledge of graphs.

Texture and graph paths are relative to carve's working folder, or absolute; the `.carve` file keeps them relative to itself. A texture is drawn only on faces with UVs, and `check` and `set_material` warn of faces without them. `render` draws a material face with the engine's PBR shading under a fixed sky, so metal reads. `export` writes each material as a glTF metallic-roughness material with its PNGs embedded.

`samples/barrel-textured.carve` is the barrel with `staves`, `iron`, `end-grain` and `rune-stave` materials from `samples/textures/`, and `samples/barrel-planks.carve` is the same barrel with its staves from patina's planks graph. `samples/barrel-weathered.carve` is the barrel with raised hoops and two materials that read the mesh, `samples/graphs/weathered-iron.texgraph` on the hoops (worn bright on their rims, from `mesh_curvature`) and `samples/graphs/weathered-staves.texgraph` on the staves (grime beside the hoops, from `mesh_occlusion`); open it and `render` to see the bake, or `render` `{"mode":"uvs","image":{"graph":"samples/graphs/weathered-iron.texgraph","output":"wear"}}` (from the repo root) to see the wear map in the layout.

## Baked maps

`bake` writes PNG maps of one mesh, worked in its UV layout, for `define_material` to take as they come back. It changes nothing in the model (no undo step, nothing to save). The faces it bakes need UVs, and no two may share a texel.

- `maps` picks from `masks` (a grey mask for each face group and each material), `base_colour`, `curvature` (convex and concave edges, for wear in a texture graph), `occlusion`, `orm` (occlusion, roughness and metallic in one RGB file, as glTF reads them) and `normal` (the hard edges rounded over `bevel.width` metres, with no extra geometry). The default is `masks` and `base_colour`.
- `surface` gives a colour, roughness and metallic per group or material, a later entry winning a face two of them name. `occlusion` needs `occlusion.reach` in metres; `curvature` and `normal` need a `width` in their `curvature` and `bevel` blocks.
- `size` is a power of two from 64 to 4096 (default 1024) and `folder` defaults to `textures`, relative to carve's working folder. A bake always overwrites; the result gives each file's path in the form `define_material` takes, with its coverage and its range of values.
- Beyond the padding, where no island reaches, a mask and `occlusion` hold white and `curvature` 128, the values the mesh graph nodes read there, so a node and its bake are one image; `base_colour`, `orm` and `normal` hold black.

On `samples/wrench.carve` (`open` it first), the bake in `bake`'s own description, then a material from it:

1. `bake`: `{"mesh":"wrench","folder":"textures","size":512,"maps":["masks","base_colour","orm"],"surface":{"all":{"base_colour":"#80858A","roughness":0.4,"metallic":1},"rubber":{"base_colour":"#282A2E","roughness":0.88,"metallic":0},"red":{"base_colour":"#B02A22"}},"occlusion":{"rays":32,"reach":0.035}}`. It writes `textures/wrench.base_colour.png`, `textures/wrench.orm.png` and a mask for each group.
2. `define_material`: `{"name":"wrench","base_colour_texture":"textures/wrench.base_colour.png","metallic_roughness_texture":"textures/wrench.orm.png","occlusion_texture":"textures/wrench.orm.png"}`, the one ORM file in both slots.
3. `set_material`: `{"material":"wrench","group":"all"}`, the wrench's group of every face.

## Characters

A character is a model with a skeleton, bone weights and clips. `export` then writes a skinned `.glb`. The examples are one small figure: a mesh `body` and a box `hat` of 8 vertices on its head, with this skeleton.

- `define_skeleton` sets every bone, in order, each `{name, parent, position, rotation}` local to its parent, with parents before children:

  ```json
  {"bones":[{"name":"hips","parent":null,"position":[0,1,0],"rotation":[0,0,0,1]},{"name":"spine","parent":"hips","position":[0,0.3,0],"rotation":[0,0,0,1]},{"name":"head","parent":"spine","position":[0,0.4,0],"rotation":[0,0,0,1]}]}
  ```

  `get_skeleton` reads the bones back, with where each one rests in model space.
- `weigh` weights a mesh by distance to the bones: `{"mesh":"body","replace":true}`. `set_weights` overrides vertices, or a face group, by hand; this binds the whole hat to the head: `{"mesh":"hat","vertices":[0,1,2,3,4,5,6,7],"weights":{"head":1}}`. `get_weights` reads them back and lists any unweighted vertices.
- `define_clip` makes a named clip from rotation and translation keys per bone. Values are absolute and local to the parent, and each channel part has its own interpolation, `LINEAR` (the default) or `STEP`. A nod of the head, 20 degrees about X and back:

  ```json
  {"name":"nod","duration":1,"loop":true,"channels":{"head":{"rotation":{"interpolation":"LINEAR","keys":[{"time":0,"value":[0,0,0,1]},{"time":0.5,"value":[0.17364818,0,0,0.98480775]},{"time":1,"value":[0,0,0,1]}]}}}}
  ```

  `get_clips` reads clips back and warns of a looping clip that does not close. `delete_clip` removes one.
- `render` draws the model in a `pose`, or at a `clip` and `time`: `{"clip":"nod","time":0.5}`. `bones: true` draws the skeleton over it (`bone_labels: true` names the bones), and `weights` with a bone's name shows that bone's weights as heat, with unweighted vertices magenta.

`export` takes a `mode`:

- `model` (the default) writes the skinned mesh, its materials, the skeleton and one animation per clip. It refuses unweighted vertices unless given `allow_unweighted: true`.
- `clips` writes the skeleton and clips with no mesh. It is one animation file that every character sharing the skeleton can use, and the game loads it with `LoadAnimationSet`.
- `piece` with `meshes` writes chosen meshes alone, with the whole skeleton in the same order, as a costume part the game swaps at runtime on the body's pose: `{"path":"models/figure.hat.glb","mode":"piece","meshes":["hat"]}`.

`render_glb` draws an exported `.glb` through the engine's own loader and GPU skinning, at rest or at a `clip` and `time`: `{"path":"models/figure.glb","clip":"nod","time":0.25}`. A `render_glb` frame and a `render` frame of the same model, view, size, clip and time line up, so the two can be compared.

`export` also warns when a model passes a game's limits on triangles, submeshes or height, read from the first `carve-limits.json` found in the `.glb`'s folder or a folder above it (or the one `limits` names). `write_limits: true` creates the file with starting numbers to edit. `samples/gardener.carve` is a rigged, animated character, and `samples/gardener-soft.carve` is the same character subdivided and smoothed.

## Morph targets

A morph target is a mesh in another shape, the same vertices moved, that a game blends in by a weight from 0 to 1. One target name is one dial across the model, so meshes that move together use the same name.

- `define_target` makes one from absolute `positions`, or from a `.carve` `file` holding the same mesh edited (the same vertices and faces, moved). On `define_mesh`'s unit cube this raises the top and spreads it: `{"name":"Bulge","positions":{"2":[1.1,1.3,-0.1],"3":[-0.1,1.3,-0.1],"6":[1.1,1.3,1.1],"7":[-0.1,1.3,1.1]}}`. A name the mesh already has replaces that target.
- `get_mesh` lists a mesh's targets, and with `target` reads one back. `delete_target` removes one: `{"name":"Bulge"}`.
- `render` with `targets` draws the model at those weights, `{"targets":{"Bulge":1}}`, before any `pose` or `clip` skins it. `render_glb` takes the same `targets` for an exported file.
- `export` writes each target as a glTF morph target, and its result names them in glTF target order.

`samples/arm.carve` is a rigged arm with `Bulk` and `Lean` targets and a `Curl` clip; `samples/arm-lean.carve` is the arm's cage in the `Lean` shape, before subdividing, which is the file `Lean` was made from with `file` (the arm in `arm.carve` has since been subdivided, so the two no longer match).

## patina: texture graphs

`patina` is a second MCP server, beside carve, for texture graphs (D-7): an agent
defines a graph of nodes, edits it, reads it back, looks at it, measures it, and
saves it as a `.texgraph` file whose PNGs a carve material wears. Add it to the
same `.mcp.json`, next to carve's entry:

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

Its tools: `define_graph` (the whole graph, as a `.texgraph` body), `nodes` (the
node catalogue), `edit_graph` (a list of operations, all or nothing: `set_node`,
`remove_node`, `connect`, `disconnect`, `set_params`, `set`, and
`set_parameter`, `set_parameters`, `remove_parameter` for exposed parameters),
`get_graph`, `save`, `open`, `push_snapshot` / `pop_snapshot` to try a change
and go back, `swatch`, `export` and `check`. Every fault names its node and its
port or parameter. A graph with faults can be opened and fixed with
`edit_graph`, but not saved, swatched, exported or checked. Each tool's
description says what it takes and returns, with worked examples; this section
is the overview.

### Nodes

`nodes {}` lists every node type with its inputs, outputs, parameters (kind,
range, default) and a worked example; `nodes {"type":"tiles"}` gives one.

- Sources: `noise` (value noise), `worley` (cells), `fbm` (layered noise),
  `gradient`, `colour`, and the patterns `tiles` (tiles and bricks, with gaps,
  bevel and jitter), `stripes` and `shape` (a circle, square, ring, diamond or
  polygon in each cell of a grid), and `image` (a PNG read in by `path`,
  relative to the graph's file, as `colour`, `grey` or `normal`: a map carve's
  `bake` wrote, such as a bevel normal, beside the generated ones).
- Filters: `levels`, `blend` (`mix`, `multiply`, `add`, `subtract`,
  `difference`, `min`, `max`; `difference` against a flat level draws a thin
  line where a noise crosses it), `warp` (domain warp), `blur`, `gradient_map`,
  `transform` (offset, tile, mirror, free rotation and scale), `distance` (from
  a mask's edge), `height_to_normal` and `normal_blend` (a detail normal laid
  over a base normal by reoriented normal mapping, so a bump keeps its tilt on a
  bevel; `strength` 0 to 1 fades the detail).
- Structure: `output` (one per role), `input` (an image input of a graph used
  as a node) and `graph` (another `.texgraph` used as one node).

### Outputs and export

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

### Exposed parameters and graphs as nodes

A graph may declare `parameters`, each driving one or more node parameters
(`"layout.gap"`) and taking the narrowest range of what it drives; `get_graph`
lists them, and `edit_graph`'s `set_parameters` changes them. `swatch`, `export`
and `check` take `parameters` for that call only, so one graph gives variants
without being changed.

A `graph` node uses another `.texgraph` by `path`, relative to the file of the
graph that uses it (a graph never saved: patina's working directory). Its other
parameters are the nested graph's exposed parameters by name; its inputs are
the nested graph's `input` nodes, so a reusable graph can be a filter; its
outputs are the nested graph's outputs (`wall.base_colour`). Graphs that use
these, or an `image` node, are format version 2; every other file is written as
version 1.

An `image` node covers the whole square whatever the PNG's size: at the graph's
size it is read texel for texel, at any other bilinear and wrapping, so it
tiles (below half the graph's size it reads the 2x2 texels around each centre,
so a line one texel thin can drop out). `kind: normal` decodes each channel as
2c / 255 - 1 and makes the vector unit length, as `height_to_normal` gives it. It reads 8-bit greyscale, grey +
alpha, RGB and RGBA PNGs, not interlaced, and ignores alpha; a missing file or
one it does not read is a fault on its `path`. `open` and `get_graph` name the
file it reads, and a carve material's graph slot is baked again when the PNG
changes.

### Looking: swatch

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

### Measuring: check

`check` measures outputs as numbers rather than by eye, and lists each problem
with its share of texels, the worst texel and the fix in words. It reports and
never refuses a graph that evaluates. It looks at the open graph (at its size,
at most 2048, with `parameters` if given), or at PNG files given as `files`,
each `{path, role}`; role `metallic_roughness` is a packed `roughness.png` as
export writes it. The rules:

- `base-colour-range`: base colour too dark or too bright for game lighting
  (outside 20 to 245 sRGB, or under 120 for metal), in over 1% of texels.
- `metallic-not-binary`: metallic between 0.1 and 0.9 in over 5% of texels.
- `normal-not-unit`: normals not of unit length.
- `one-value`: a greyscale output of one value, a mask that masks nothing.
- `does-not-tile`: a seam where the texture wraps.

### Samples

`samples/graphs/` holds a graph per material, each with its exported PNGs and
its swatch sheet in a folder of its name: `planks`, `cobblestones`, `bricks`
(with mortar, tint and jitter exposed; `bricks/variants/grey/` is its grey stone
variant), `fabric`, `marble` (veins by `blend`'s `difference`), `painted-metal`,
`floor-tiles`, `grime` (a filter graph with an `input`), `old-wall` (the
bricks and the grime used as `graph` nodes) and `bevelled-slabs` (a stone bump
laid by `normal_blend` over a bevel normal baked by carve's `bake`, read by an
`image` node from `bakes/slabs.normal.png`; `bakes/slabs.carve` is the 4 x 4
slabs it was baked from, `bake` `normal` at 256 with `bevel.width` 0.02).
`weathered-iron` and `weathered-staves` read the mesh (`mesh_curvature`, `mesh_occlusion`,
`mesh_mask`, `mesh_position`): patina has no mesh, so it evaluates those nodes on neutral
stand-ins (curvature 0.5, occlusion 1, mask 1, position `#808080`) and says so in `get_graph`,
`open`, `swatch`, `export`, `check` and `save`, also for a graph that nests one (the node
named as expanded, `g/edges`); the real maps come from the mesh when a carve
material names the graph. Their PNGs are the neutral ones (`wear` and `grime` are black),
so `check` reports `one-value` on those two outputs and nothing else, its fix saying they may be
flat only because the mesh inputs are neutral here: to see the real map, draw it in carve with
`render` mode `uvs` and the graph as `image`, and if it is flat there too, widen its levels (any
output reading a mesh node, nested or not, is told the same).
`samples/graphs/faults/` holds two graphs that `check` finds faults in.

### A worked example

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
5. In carve, started in the same folder, with UVs on the faces (above):
   `define_material`
   `{"name":"bricks","base_colour_texture":"textures/bricks_grey/base_colour.png","normal_texture":"textures/bricks_grey/normal.png","metallic_roughness_texture":"textures/bricks_grey/roughness.png","occlusion_texture":"textures/bricks_grey/occlusion.png"}`,
   then `set_material` puts the bricks on them.

### What is slow or bounded

`export` at 8192 evaluates in tiles, one output at a time, so the process stays
under 2 GB (the planks' four outputs peaked at about 0.7 GB), but it is slow,
and most of that is evaluating the graph: the planks' four outputs took 28 to
31 s in a release build and 2.8 to 4.1 minutes in a debug build (168, 233 and
248 s on a busy machine), with each PNG 0.3 to 1 MB. The encode was timed apart
from the call, by a harness that times `PngWriter.Write` of each output to a
file: 0.6 to 1.1 s for all four in a release build, 1.4 s in a debug one, so it
is the encoder's cost, not a share measured inside `export`. A client with a
short call timeout should ask for one or two outputs at a time. `blur` and `distance` are
the slowest nodes at 8192 (about 2 minutes and about 20 s); the 10 s target for
each is T-159's, not yet met. `swatch` and `check` stop at 2048.

## License

Carve is released under the [MIT license](LICENSE).
