# Dense meshes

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

`define_mesh`, `primitive`, `wall`, `prism`, `sweep`, `move`, `rotate`, `scale`, `align`, `mirror`, `extrude`, `delete`, `merge_faces`, `bridge`, `plane_cut`,
`loop_cut`, `bevel`, `solidify`, `knife`, `subdivide`, `tessellate`, `decimate`, `displace`, `bulge`, `undo`, `clear`, `save_script`, `run_script`, `open`, `check` and `export` take
`verbosity`:

```
verbosity: "silent"     {"ok":true}: no counts, no ids, no warnings; the change is made all the same
verbosity: "summary"    the result as above, each kind of four or more on one line (the default)
verbosity: "full"       the same, with every warning one per line, and `moved` (`displace`, `bulge`, `move`, `rotate`, `scale`), `deleted` (`decimate`), `split` and each of its `pieces` (`tessellate`, and `displace` with `refine`) as the whole list, not `{count, first}` with the first 10
```

`check` at `silent` answers its own `ok` (`{"ok":false}` on a broken mesh), and
`export` answers the same JSON although its result is otherwise a line of text. A
tool error is returned whole at every level, and any other value is a tool error.

The tools that change the model or write a file take it too, on the same three
levels: `define_part`, `keep_level`, `define_group`, `set_colour`,
`define_material`, `set_material`, `define_layer`, `move_layer`, `delete_layer`,
`set_shading`, `mark_edges`, `set_uvs`, `project_uvs`, `relate`, `unrelate`, `define_skeleton`, `set_weights`, `weigh`, `define_clip`,
`delete_clip`, `define_target`, `delete_target`, `detach`, `delete_mesh`, `save`, `bake`
and `displace`.
At `silent` each answers `{"ok":true}` with the change made (the file written, for
`save` and `bake`); `summary` is the result as it was, and `full` the same, since
none of these but `displace` shortens a list of warnings; `displace` groups its
mesh report at `summary`, and its `full` lists every warning. The tools that only read (`get_mesh`,
`get_parts`, `get_skeleton`, `get_weights`, `get_clips`, `select`, `section`,
`measure`, `cast_ray`, `render`, `render_glb`, `help`) take none.

`unwrap` takes `verbosity` too, and answers a summary, not every island: the
count (`islands`, with `single_face_islands`), `fill`, `scale`, the worst
`stretch` named by its island's lowest face, the `flipped` total and `largest`,
the five largest islands by face count. `full` adds `all`, every island.

Measured through the real `carve` on `samples/arms-cage.carve` and the tool
sources beside it (`cutter-src`, `toolkit-src`, `scanner-src`;
`DenseRunProcessTests`), characters of the result text at `summary`, the
default, beside the same calls before warnings were grouped; every result is within the 2,000-character budget, and at `silent` each
is `{"ok":true}` (`check` its own `ok`):

| Call | Characters | Before grouping |
|---|---|---|
| `open` the cage | 248 | 1,156 |
| `check` the cage | 730 | 1,434 |
| `export`, skinned: after two subdivides and a move (before grouping, the 590-face cage) | 1,039 | 2,038 |
| `subdivide`, once then twice | 319, 332 | 373, 386 |
| `check` after two (reads `ok: true`) | 766 | 1,467 |
| `delete` 200 faces (798 open edges) | 1,119 | 41,310 |
| `check` after it | 873 | |
| `check` after `project_uvs box` (280 overlapping pairs) | 849 | 43,700 |
| `unwrap` wrench, cutter, toolkit, scanner | 787, 794, 790, 786 | 4,778, 11,371, 16,086, 8,089 |

`verbosity: "full"` lists every warning (40,389 characters for the 798 open
edges); the exported cage holds 18,976 triangles.
