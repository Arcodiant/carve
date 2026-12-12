# Scripts: save_script and run_script

For the session, carve keeps every call that made an undo step ([From an empty file to a game](modelling.md)). `save_script` writes that list as a `.carvescript` file, one statement per call, that a person or an agent can read and edit; `help {"topic":"scripts"}` gives the format. A file a call read (`open`'s path, a texture, a graph, a script `run_script` ran) is written as a path relative to the script, and one with no such path (another drive) refuses the save. A `run_script` call is one statement, `run_script(path: ..., params: {...})` (or `source: "..."` for a source run), not the statements it ran; if that script has changed or gone since the run, `save_script` warns, naming it, since a replay will not match until it is put back. When the model holds meshes no script run made, the file may end with a `detach` line naming them, so that a run of it records only what the session recorded. A call that left out `mesh` while the model had one mesh is written with that mesh's name (`extrude(mesh: "mesh", ...)`), so the script means the same on a model with more meshes; `open` is written as sent. Ids are as the calls gave them, so an edit that changes the topology shifts the ids a later line names. To keep a line meaning the same elements, give a `faces`, `vertices` or `edges` argument of any tool that changes the model as a `select` query in place of its ids: `move(faces: {"where": "normal.y > 0.9"}, by: [0, 0.5, 0])` raises whatever faces up there are when it runs. The query is matched on the call's mesh as the call starts, the script keeps the query as written, and a query matching nothing is refused, naming the argument (`faces: the query "normal.y > 2" matches no faces of the mesh; ...`). The worked call, on `define_mesh`'s unit cube and then `extrude` `{"mesh":"mesh","faces":[1],"distance":0.5}`, is `save_script` `{"path":"cube.carvescript"}`, which writes:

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

`samples/gatehouse.carvescript` is the gatehouse scenario's session as such a script: 15 statements, 66 lines, from the slab to the bridge of the window loops and the `detach` of its hand-made mesh; `clear` then `run_script` of it saves `samples/gatehouse.carve` byte for byte.

`run_script` runs such a file on the current model: each statement is a call of its tool, with the same checks, and a relative file argument resolves against the script's folder. It is all or nothing and one undo step: a statement its tool refuses is a tool error naming its line, the tool and the tool's message, and leaves the model, undo history and the list of calls as they were. Tools that change nothing (`save`, `export`, `render`, the queries) and `undo` are refused as statements, before anything runs. The list of calls gets the one `run_script` call, its path and params as given, so `save_script` afterwards writes that line; a script with a `clear()` or a whole-model `open` in it starts the list again at it. The worked call, on an empty model with `slab.carvescript` holding

```
define_mesh(vertices: [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0]], faces: [[0, 1, 2, 3]])
extrude(faces: [0], distance: 0.5)
```

is `run_script` `{"path":"slab.carvescript"}`, which returns `{"statements":2,"meshes":[{"name":"mesh","vertices":8,"faces":5,"edges":12,"closed":false,"bounds":{"min":[0,0,0],"max":[1,1,0.5]},"warnings":[...]}]}`.

A script is also a small language (`help {"topic":"scripts"}` is its reference): `param steps = 8` declares a value the call's `params` object may override (`run_script` `{"path":"stairs.carvescript","params":{"steps":12}}`), `let` names a value or a tool's full result, `fn` defines a function of its arguments, `for i in 0..n { ... }` and `if`/`else` steer, `#` starts a comment, and built-ins such as `str`, `sqrt`, `sin`, `min` and `len` compute. A run may take at most 250,000 faces in the meshes it creates and 1,000,000 steps, and may build no string past 1,000,000 characters and no list past 1,000,000 items (the person's ruling, 2026-11-29), nor give a tool more than 100,000,000 characters of JSON (enough for any mesh those caps allow, the person's ruling, 2026-11-30) or 64 deep. A `run_script` statement runs another script, its path from the calling script's folder, nested up to 8 deep; a cycle is refused naming the chain, and the whole run shares the budgets and is still one undo step. `samples/stairs.carvescript` is the worked example: one solid block per step, meshes `step1` to `step8` by default. `samples/stairs.carve` is that script run, beside a hand-made `landing`, as the staircase scenario saves it.

Every run records in the model (and in a saved `.carve`) its script's path and SHA-256, its params and the meshes it made, so running a script again replaces only what it made: running `stairs.carvescript` at 12 steps on a model that holds its 8 steps and a hand-made `landing` gives twelve steps and leaves the landing as it was, and at 4 steps removes `step5` to `step12`. A statement that changes or deletes a mesh the script did not make is refused, naming the line and the owner (`line 12: define_mesh: 'post_3' was made by hand, not by this script`). A step edited by hand since the run is still replaced, and the result warns that the edits were lost; `undo` takes the whole rerun back. `detach` `{"meshes":["step3"]}` cuts a mesh loose from its script, so it is hand-made from then on and a rerun that would make it again is refused; a placed part's mesh loses its placement too, and its instances stay the script's, so a rerun that no longer places it makes the next placement of its call the owner. `delete_mesh` `{"mesh":"post_3"}` removes one whole mesh, one undo step and a statement a script may run: an agent clears a hand-made old attempt out of a script's way with it before the run; it refuses an unknown mesh and one a part uses (naming the part), inside a run one the script may not change, and drops a generated mesh from its run's record. A whole-model `open` adds `out_of_date` naming each recorded script that is missing or has changed since its run, with its meshes; it reruns nothing.

## Part functions

A script can declare a part once and place it many times. `part joist(length) { ... }` declares a part function: its body is tool statements that build the part at the origin. `place(part: joist(4), name: "joist_1", translation: [1, 2.875, 2])` places it, with `define_part`'s `parent`, `translation`, `rotation`, `scale`, `uv_offset`, `keep` and `moves`; `place` is the one statement that is not a tool.

```
part joist(length) {
  primitive(kind: "box", name: "joist", size: [0.2, 0.25, length])
}
part pane(w, h) {
  primitive(kind: "box", name: "pane", size: [w, h, 0.01])
}
part window(w, h) {
  primitive(kind: "box", name: "sill", size: [w + 0.2, 0.05, 0.2], centre: [0, -h / 2, 0])
  primitive(kind: "box", name: "head", size: [w + 0.2, 0.1, 0.2], centre: [0, h / 2, 0])
  place(part: pane(w, h), name: "glass")
}
for i in 1..4 {
  place(part: joist(4), name: "joist_" + str(i), translation: [i, 2.875, 2])
}
place(part: window(1.2, 1.4), name: "window_north", translation: [2, 1.7, 0])
```

- **Built once.** The first `place` of a call runs its body on a model of its own, and every mesh the body makes is joined, in the order made, into one mesh under the placement's name (`window_north` holds the sill and the head). A later call with equal arguments, equal by value (`1.20` is `1.2`), builds nothing: it is an `instance_of` the first placement, so `joist_2` and `joist_3` show `joist_1`'s mesh, and the face budget counts it once. A body that makes no mesh places an empty part, a group or a pivot.
- **Children.** A body may place children, named `placement/child` under the placement (`window_north/glass`). A repeat call's children are instances of the first call's children, and its empty children are copied.
- **Refused**, naming the line: in a body, `open`, `clear`, `run_script`, `define_part`, `delete_mesh`, `detach`, `keep_level` and the skeleton, weight, clip and target tools, before anything runs; a file read in a body, a `define_material` texture or a `displace` `source` `graph`, since a part function does no I/O; a placement name holding `/`, or one placed twice; a `parent` that is not a placement made earlier by the same script outside any body (or, in a body, earlier in that body); a scale below 0 (a mirrored part is a second part function, or `mirror` inside the body); a material a body defines under the name of one the model has, defined differently; interior and outward meshes in one body.
- **Recorded.** The run's record keeps each placement (name, function, arguments, call key and `instance_of`), and placed parts are the run's own as its meshes are: a placement replaces only a part its own script placed, and a rerun removes the placements it does not make again. The result adds `parts` `{"built":3,"owners":3,"instances":2,"empties":0}` for the script above; each owner's mesh is reported under `meshes`.
- **A rerun builds only what changed.** A placement whose call key is the one its record holds for that name, with its owner's mesh not edited by hand since, keeps its mesh and part and its body does not run; its `translation`, `rotation`, `scale`, `uv_offset`, `keep` and `parent` are still applied as written. A changed or new key is built; when an owner's key changes, the next placement of the old key becomes its owner. A part whose body placed children runs that body again (a child's placement is written there), and its unchanged children are still kept; so does a body that defines a material, so the material is there and checked as in a run from `clear`. An owner's mesh edited by hand is rebuilt, with the warning that its edits were lost. Whatever was kept, the model is byte for byte what the same script makes from `clear`, its meshes, parts and materials in that order, save what the script does not own, which stays: a hand-made mesh, material or part, and, in a script that does not start with `clear()`, a material it once defined and no longer does. Keeping is only speed, and works after `save` and `open` too, since the keys are in the file's record. The result adds `rebuilt` and `kept`, the placement names (past three, a count and the first three, unless `verbosity` is `full`), and `parts.built` counts only the keys built.

`samples/stone-room.carvescript` is the worked example for part functions: a stone room, 6 by 4 by 3 metres, in 116 parts. Its part functions (`stone_wall`, `window`, `door`, `niche`, `beam`, `tile`, `boards`, `pane` and `handle` for the children, and `group` for the empty parts) are placed by `place`: the window's frame is a `sweep` round the opening with a `prism` mullion and a `glass` child; the door is a `prism` slab with a `handle` child swept along a bent path; the 96 floor tiles and 5 beams are one build each, and every tile carries a `uv_offset` equal to its position so the floor's UVs run on across tiles. Change `beam`'s outline and run it again: `rebuilt` names the five beams (and the window and door, whose bodies place children and so run again), and every instance follows. `samples/stone-room.carve` is that script run, as scenario-room saves it. A part named as a tool (`wall`) cannot call that tool in its body, since the call reads as the part placing itself, so the wall part is `stone_wall`.

An agent that has written a whole script need not write a file first: `run_script` `{"source":"clear()\ndefine_mesh(...)"}` runs the text given (at most 1,000,000 characters) as a file's would run, with the same budgets, nesting limit and `line L:` errors, and with carve's working directory as its folder for relative file arguments. A call gives exactly one of `path` and `source`, either with `params`. A source run is not recorded (the person's ruling, 2026-12-03): its meshes are hand-made once it ends, so sending it again, changed or not, is refused where it remakes them, unless it starts with `clear()`. A `run_script(source: "...")` statement inside a script file runs as though its text stood in that file: what it makes is recorded under the file, so rerunning the file replaces it (the filter's answer, 2026-12-03). `save_script` writes a source call as `run_script(source: "...", params: {...})`, the text as one string; relative paths inside the text are kept as written, so a replay resolves them against carve's working directory, not the saved script's folder.

The loop this is for: explore with calls and renders, `save_script` to keep the steps, edit the script (anywhere, where its statements name elements by query; from the end where they name ids), then `clear` and `run_script` it to rebuild the model in one step.
