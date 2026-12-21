# Parts and levels

The meshes of a model are the parts of a part tree, which places them as the game will. A named mesh is a top-level part at the origin until it is placed. `samples/rover.carve` is one: a chassis with a cab, a mast carrying a lamp, and four wheels under two empty axle parts, three of them instances of `Wheel_FL`. The examples are on it (`open` it first).

- `define_part` places a part, or makes one with no geometry of its own: an empty part (a pivot or a group, such as an axle) or an instance, which shows the geometry of the part it is `instance_of`. It takes `parent`, `translation`, `rotation` (a unit quaternion), `scale`, `envelope`, `moves`, `keep` and `uv_offset`, and on a part that exists it changes only what is given. This turns the mast an eighth of a turn about +Y: `{"part":"Mast","rotation":[0,0.38268343,0,0.92387953]}`. Edits take `mesh` with a part's name and work in the part's own space, so placing a part never changes its ids.
- `keep` and `uv_offset`. `keep: true` gives a part its own node in the default export, as `moves` does, without saying it moves. `uv_offset: [u, v]` shifts the UVs a part shows, in metres, in what `render` and `check` draw: the stored mesh is unchanged, so instances share one mesh and each can lay its texture on where the one before ends (a second 1 m tile at `uv_offset: [1, 0]` runs the checker on across the pair; a whole-unit offset repeats the same cells, a fractional one shifts them). It is allowed on an owner and an instance and refused on an empty part. `get_parts` reports both; a file holding either is Carve file version 13. `help {"tool":"define_part"}` has a worked example of two tiles.
- Part functions: a script's `part` block builds a part once at the origin and `place` puts it in the tree, a repeat call with equal arguments as an instance of the first and the children a body places named `placement/child` ([Scripts](scripts.md#part-functions)).
- `get_parts` reads the tree back: each part's placement, vertex and face counts, kept levels, bounds in its own space and in the model, and warnings. An `envelope` is the box a part and everything under it should stay inside; leaving it is a warning in `get_parts` and `check`, never a refusal.
- `keep_level` keeps the parts' geometry as a numbered level, so a blockout (level 0) stays while the parts are refined: `{"level":1}`. Edits change only the live geometry. `get_mesh` with `level` reads a level back, and `render` with `level` draws each part at its newest kept level at or below it: `{"level":0}`.
- `render` with `part` draws that part and the parts under it, each where it is placed: `{"part":"Mast"}`.
- `export` keeps a glTF node only for a part marked `moves` or `keep`: the rest are merged into the root node, each kept part is a child node under its nearest kept ancestor, and instances share one glTF mesh. `export` with `mode: "scene"` gives every part a node under its name (empties too, a `/` in a name kept) with its own local transform and nothing merged, for a game that reads it with `SplitParts`; a skeleton or morph targets are refused there. The root node is named after the file, so an export (either mode) of a file named like a part that gets its own node (a part that moves or is marked `keep`; every part in scene mode) is refused, naming the part: rename the file or the part. An instance whose `uv_offset` differs from the others' gets its own glTF mesh with its UVs shifted (the game's loader reads no `KHR_texture_transform`). `export`'s description works through the rover.
- `export` of a model with an LOD 1 or higher writes the LOD chain, in modes `model` and `scene`: each node it keeps holds no mesh of its own and gets children `Mast_LOD0`, `Mast_LOD1`, ..., each what the node holds drawn at that LOD. Empyrean groups them by name and switches them by size on screen: place one with `"LodGroup": "models/rover.glb#Mast"` in a scene, one for each group. A default load, and so `render_glb`, draws every level at once, overlapped. A node that draws nothing at an LOD ends its group at the level before. The answer gives each LOD's triangles against its budget and names the groups. It warns of an LOD over budget, and of moving parts: a group stands where the part is at rest, and a game that moves a part under `ModelParts` draws its levels overlapped (engine need 13). A skinned model, or one with morph targets, exports LOD0 only, with a warning (engine need 14).

## Relationships

A model keeps named relationships between its parts, declared with `relate` and dropped with `unrelate`. They are kept through every edit and undo, written by `save_script` as statements and saved in the Carve file (version 14, 15 with a layered material, 16 with an LOD or a collision level). Declaring one moves nothing; it records what should stay true.

- `rests_on {a, on?, axis?}`: `a` sits on `on`, moving along `axis` (`-y` by default). With `on` left out, `a` rests on the ground, the plane y = 0.
- `centred_on {a, on, axes}`: `a`'s centre is `on`'s along each of `axes` (`"z"`, `"xz"`).
- `clear_of {a, b, min?}`: `a` keeps at least `min` metres from `b`.
- `symmetric {a, b?, axis, at?}`: `a` mirrors `b` across the plane `axis = at`; with `b` left out, `a` is symmetric in itself.

Every kind takes a `tolerance` in metres, 1 mm by default. A relationship with a name the model has replaces it in place. On the rover: `relate {"name":"cab-seat","kind":"rests_on","a":"Cab","on":"Chassis"}`, then `unrelate {"name":"cab-seat"}` drops it. The parts must exist when declared; a part deleted later leaves its relationship kept. A part function's body cannot relate: relate the placed parts at the script's top level.

### Whether they hold

After every call that changes the model (each edit, `relate` and `unrelate`, `undo` and `open`), while the model has a relationship, the result gains a `relations` block; a `run_script` carries one for the whole run, not one per statement. At verbosity `silent`, and on a model with no relationship, there is none, so every other result is unchanged. A broken relationship is a warning: the edit lands.

```
define_part {"part":"Cab","translation":[0.5,0.85,0]}   (on samples/rover-related.carve)
-> { ...define_part's usual result...,
     "relations": {"held":5,
       "broken":[{"name":"cab-seat","kind":"rests_on","new":true,"measured":{"gap":0.05},"tolerance":0.001,
                  "message":"Cab is 0.05 m above Chassis along -y"}],
       "fixed":[]} }
```

`new` marks a relationship this call broke (it held before); `fixed` lists those it mended. One the call declares anew (with `relate`, also replacing one by name, or arriving with a whole-model `open`) is neither. Each is measured on the parts' live geometry, never a kept level:

- `rests_on` holds when the gap along `axis` is within the tolerance: how far `a` moves along `axis` before it meets a face of `on` that faces against `axis` (one it can sit on), or to the ground the lowest vertex's height; `measured` is `{gap}`, null when `a` is not over `on`. Unlike `measure`'s gap, touching is not enough: `a` touching `on` from the side or hanging under it does not rest on it.
- `centred_on` holds when the centres of the two parts' world bounds differ by at most the tolerance on each axis; `{offset:{z}}`.
- `clear_of` holds when the surfaces do not cross (a point of one strictly inside the other, where that one is closed, counts as crossing), neither lies inside the other, and the distance is at least `min` less the tolerance; `{distance}`, null when one lies inside the other and they are farther apart than `min` plus the tolerance. Against an open part containment is not tested, which the state notes rather than breaks.
- `symmetric` holds when every vertex of each part lies within the tolerance of the mirror of one of the other's; `{worst}`, the farthest any lies.

A part deleted or emptied breaks its relationship (`"part Cab does not exist"`, `"part Cab has no geometry"`). `check` gives each broken one as a warning, `"relation cab-seat: Cab is 0.05 m above Chassis along -y"`, so `ok` is false, and `get_parts` lists them all beside `parts` as `relationships:[{...as declared, holds, measured, message, note?}]`. `samples/rover-related.carve` is the rover with six relationships, all holding: `cab-seat`, `mast-seat`, `wheel-down` (on the ground), `cab-centre` (in z), `wheel-clear` (min 0.01) and `front-pair` (symmetric across z = 0); `help {"tool":"relate"}` walks through them.

## LODs and collision

A model keeps LODs (M-12) as cuts through its part tree, and the kept level its collision mesh is made from. They are kept through every edit and undo, written by `save_script` as statements, and saved in the Carve file (version 16).

- `define_lod` defines an LOD, replacing the one of that number: `{"lod":1,"budget":400,"cuts":[{"part":"Cab","level":0},{"part":"Axle_F","level":0}]}`. LOD 0 is the live model and takes a budget only. A cut is `{part, level}`, `{part, drop: true}`, `{depth, level}` or `{depth, drop: true}`: a part covers it and every part under it, a depth (top level is 0) every part at that depth or deeper. A covered part draws its newest kept level at or below `level` (nothing when it has none), `drop` leaves it out, a part no cut covers draws live, and where cuts overlap the coarsest wins. An LOD 1 or more with no cuts is accepted and draws the live model. LOD numbers run from 1 with no gap.
- `delete_lod` `{"lod":2}` removes the highest LOD; a middle one is refused, naming the highest.
- `set_collision` `{"level":0}` marks the kept level the collision mesh is made from: each part's newest kept level at or below it, placed in the model. `{"level":null}` clears it. The answer lists the parts and their points.
- `get_parts` gives each LOD's triangles (instances counted) against its budget, and each collision part's points and whether it is convex. `check` warns, never refuses, of an LOD over its budget, a cut naming a part the model lacks (deleted after the cut was defined), and a collision part that is not convex, has more than 256 points or spans no volume, since Empyrean makes no hull of those.

`render` with `lod` draws one LOD as its cuts make it, at rest: `{"lod":1}`; `lod: 0` is the live model. Add `compare: true` to see whether it still reads: `{"lod":1,"compare":true,"size":256}` draws three panels side by side, LOD 0, the LOD and the difference of their silhouettes: grey where both cover a pixel, red where only LOD 0 does (lost), cyan where only the LOD does (gained). The caption counts them as a share of LOD 0's silhouette, then the LOD's triangles against its budget: `silhouette 312 of 18,420 px differ (1.69%): 280 lost, 32 gained; 608 triangles (budget 700)`. All three panels share one camera, framed on LOD 0, and `size` stands in for the distance: a small panel is a far look. A seam where a coarse part meets a refined one shows as red or cyan along it; mend the kept level. It is a measurement, with no pass or fail.
