# Asking the mesh

An agent can question a mesh instead of reading every id out of `get_mesh`.

- `get_mesh` reads a large mesh in parts. `include` names the sections to answer, by the answer's own keys (`vertices`, `faces`, `edges`, `colours`, `groups`, `materials`, `face_materials`, `uvs`, `seams`, `targets`); `closed`, `bounds`, `warnings`, `parent` and `world` are always answered. `faces` (face ids or a group's name) narrows the per-face sections to those faces, and vertices and edges to the ones those faces use. On the wrench, whose whole answer is about 53,000 characters, `{"include":["groups"]}` then `{"faces":"steel","include":["faces","vertices"]}` each answer under 25,000; ask a few sections of one group at a time, since a group with every section, or every face with its uvs, can still pass that. With neither, `get_mesh` answers the whole mesh as before. `help {"tool":"get_mesh"}` gives its worked examples on the cube.

- `check` (no arguments) lists what is wrong: inside-out shells (on a mesh marked `interior`, outward-wound ones instead: `interior-outward`), coincident or unused vertices, duplicate faces, open edges (holes), flipped or non-manifold edges, bent faces, each with the element ids.
- `select` takes a `kind` (`vertices`, `edges` or `faces`) and a `where`, and returns the ids. `where` is comparisons on a property (`y > 3.55`, `min.y >= 3.6`, `length < 0.2`) or a flag (`open`, `unattached`, `non_planar`), joined by `and`, `or`, `not` and brackets; `all` and `none` also work. For example `edges` where `open`, or `faces` where `normal.y > 0.9`.
- The server keeps no selection: pass the ids of a `select` result to `move` or `extrude` yourself, and ask again after an edit.
- `render` with `labels` (`vertices`, `faces`, `both`) draws the ids on the image, and `highlight` marks named elements. With `views` (a list of the axis views `+x`, `-x`, `+y`, `-y`, `+z`, `-z`, or `front`, `back` and the rest) it returns one contact sheet, e.g. `{"views":["+x","-x","+y","-y","+z","-z"],"labels":"faces","mode":"normals"}`. `mode` also takes `wireframe`.

`samples/leaky-shed.carve` is a broken shed to try them on.
