# Characters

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

`render_glb` draws an exported `.glb` through the engine's own loader and GPU skinning, at rest or at a `clip` and `time`: `{"path":"models/figure.glb","clip":"nod","time":0.25}`. A `render_glb` frame and a `render` frame of the same model, view, size, clip and time line up, so the two can be compared. `render_glb` takes the same `size` (up to 4096) and `output` (a `.png` path, needed above 1024) as `render`; see [Asking the mesh](asking-the-mesh.md).

`export` also warns when a model passes a game's limits on triangles, submeshes or height, read from the first `carve-limits.json` found in the `.glb`'s folder or a folder above it (or the one `limits` names). `write_limits: true` creates the file with starting numbers to edit. `samples/gardener.carve` is a rigged, animated character, and `samples/gardener-soft.carve` is the same character subdivided and smoothed.
