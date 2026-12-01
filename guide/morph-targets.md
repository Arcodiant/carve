# Morph targets

A morph target is a mesh in another shape, the same vertices moved, that a game blends in by a weight from 0 to 1. One target name is one dial across the model, so meshes that move together use the same name.

- `define_target` makes one from absolute `positions`, or from a `.carve` `file` holding the same mesh edited (the same vertices and faces, moved). On `define_mesh`'s unit cube this raises the top and spreads it: `{"name":"Bulge","positions":{"2":[1.1,1.3,-0.1],"3":[-0.1,1.3,-0.1],"6":[1.1,1.3,1.1],"7":[-0.1,1.3,1.1]}}`. A name the mesh already has replaces that target.
- `get_mesh` lists a mesh's targets, and with `target` reads one back. `delete_target` removes one: `{"name":"Bulge"}`.
- `render` with `targets` draws the model at those weights, `{"targets":{"Bulge":1}}`, before any `pose` or `clip` skins it. `render_glb` takes the same `targets` for an exported file.
- `export` writes each target as a glTF morph target, and its result names them in glTF target order.

`samples/arm.carve` is a rigged arm with `Bulk` and `Lean` targets and a `Curl` clip; `samples/arm-lean.carve` is the arm's cage in the `Lean` shape, before subdividing, which is the file `Lean` was made from with `file` (the arm in `arm.carve` has since been subdivided, so the two no longer match).
