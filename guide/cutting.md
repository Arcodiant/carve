# Cutting

Each of these edits the mesh in place and appends new ids at the end; each example is on a fresh `define_mesh` unit cube unless it says otherwise. A cut is refused, with the point and its distance, when a knife point is off the surface.

- `plane_cut` slices through a plane; with `keep` it keeps one side and caps it (the default, `both`, only splits): `{"point":[0,0.5,0],"normal":[0,1,0],"keep":"below"}`. Two cuts with tilted normals make a gable.
- `loop_cut` runs a ring of new edges round a band of faces, from one edge, at fractions along it: `{"edge":[0,3],"at":[0.5]}`.
- `knife` draws a path on a face, splitting it; a closed path cuts out a piece with its own id: `{"points":[[0.25,0.25,1],[0.75,0.25,1],[0.75,0.75,1],[0.25,0.75,1]],"closed":true}`.
- `merge_faces` joins connected faces into one, a non-planar result being a warning; after the `loop_cut` above, this puts the front's two halves back together, faces 1 and 7, into face 1: `{"faces":[1,7]}`.
- `delete` removes faces or vertices; their ids stay as `null` (tombstones) in `get_mesh`: `{"faces":[3]}`.
- `rotate` turns vertices, edges or faces, picked as `move` picks them, about an `axis` (`"x"`, `"y"`, `"z"` or a direction `[x, y, z]`) by an `angle` in degrees, right-handed, about a `pivot` (by default the centre of the bounds of what moves); a quarter turn about x, y or z is exact. Only positions change, so every id is kept. This turns the top face 45 degrees about its own centre: `{"faces":[3],"axis":"y","angle":45}`.
- `scale` scales them the same way, by one factor or `[sx, sy, sz]`, each above 0 (to flip, use `mirror`). This stretches the cube to 2 m along x, keeping the corner at the origin: `{"faces":[0,1,2,3,4,5],"by":[2,1,1],"pivot":[0,0,0]}`. Both keep a morph target's deltas as they are, as `move` does; `"transform_targets":true` turns or scales the moved vertices' deltas with them.
- `move`, `rotate` and `scale` take `symmetric`, `"x"`, `"y"` or `"z"`: each listed vertex's mirror partner across that plane through the mesh's own origin (found by position, within 1e-5 m) is edited too, mirrored; the + side leads, so listing either side or both gives the same result, a vertex on the plane stays on it, and a vertex with no partner (or two) is refused by id. `moved` lists the partners. `extrude` is not covered: extrude, then `mirror`. On a box centred on the origin (`primitive` box), `{"faces":[5],"by":[0.2,0,0],"symmetric":"x"}` moves the +x face out 0.2 and the -x face out 0.2 the other way.
- To move, turn or scale a whole mesh, give `vertices` as `{"where":"all"}` rather than every id, with `mesh` naming it: `move` `{"mesh":"slab","vertices":{"where":"all"},"by":[5,0,3]}`. Like every edit here it works in the mesh's own coordinates, so in a part tree place a part with `define_part`'s `translation`, `rotation` and `scale` instead.
- `align` places a whole mesh by its bounds instead of by an offset: `axis` (`x`, `y` or `z`), the `side` of its own bounds on it (`min`, `centre` or `max`), and `to`, a number or `{mesh, side}`, another mesh's bound on the same axis, plus `gap` (default 0). Every vertex moves by the one offset (reported as `offset`), as a `move` of the whole mesh would, morph target deltas kept. Resting the lamp on the table: `{"mesh":"lamp","axis":"y","side":"min","to":{"mesh":"table","side":"max"}}`; centring on x = 0: `{"axis":"x","side":"centre","to":0}`. Each mesh's bounds are in its own coordinates, so in a part tree place parts with `define_part`'s `translation` instead.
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
