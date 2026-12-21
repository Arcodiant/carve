---
description: >-
  export writes each kept node's LODs as sibling <node>_LODn nodes that Empyrean loads as LOD groups, and the collision level as <stem>_collision.glb, one node per part
---
# T-330 — The LOD chain and the collision file in export

**Status:** In Progress

**Pri:** P1

**Milestone:** M-12

**Batch:** — (standalone)

**Depends on:** T-327

**Verify:** server-unit, server-regression, scenario-parts, scenario-export, scenario-room, scenario-replay

## Goal

The `.glb` of a model with LODs carries the chain in the form Empyrean 0.129.0 groups (sibling `<stem>_LOD0..n`
nodes), and a model with a collision level gets a `<stem>_collision.glb` that the engine's colliders take by node.

## Scope

- **The chain.** A model with LOD 1 or more is written with it, in mode `model` and in mode `scene`.
  - Every node the export keeps (the root, every `moves`/`keep` part, every part in scene mode) loses its own mesh
    and gets children `<node>_LOD0`, `<node>_LOD1`, … `_LODn`.
  - Each child sits at the identity in its node, so the levels line up. It holds what that node holds today, drawn
    at that LOD by T-327's rule: its own geometry plus its merged static descendants'.
  - Moving instances share one glTF mesh per level, as they share one today.
  - A model with no LOD ≥ 1 is written byte for byte as today.

  ```
  rover.glb
  rover                 root, no mesh of its own
  ├ rover_LOD0  Chassis+Cab, live   ┐ LodGroup "rover"
  ├ rover_LOD1  …                   │
  ├ rover_LOD2  …                   ┘
  ├ Mast        moves
  │ ├ Mast_LOD0  Mast+Lamp           ┐ "Mast"
  │ ├ Mast_LOD1                      │
  │ └ Mast_LOD2  Mast only (Lamp dropped) ┘
  ├ Wheel_FL    moves
  │ ├ Wheel_FL_LOD0 ┐ the four wheels share
  │ ├ Wheel_FL_LOD1 │ one glTF mesh per level
  │ └ Wheel_FL_LOD2 ┘
  └ Wheel_FR … Wheel_RR  (the same)
  ```

- **A node that draws nothing at an LOD.** Its group ends at its last level that draws something, and the numbers
  stay aligned with the model's. Empyrean refuses a level node with no mesh, and glTF has no empty mesh. The export
  answer notes each truncated group, and that it shows its coarsest level from then on unless the game sets
  `CullBelow`.
- **The export answer** names the chain: the LOD count, the triangles of each LOD against its budget, and every
  group. Over budget is a warning there, as in `check`.
- **Warnings for a model with moving parts:** the levels are in the model's root space, so a game that moves a part
  under `ModelParts` would draw its levels overlapped (graphics guide *LOD groups*;
  `textures-and-models.md:125`). Record **engine need 14** in D-1's *Engine needs* table: LOD groups that move
  with their part under a split load. Cite it at the warning site (`// Interim until engine need 14: ...`).
- **A skinned model, or one with morph targets, with LODs** is written as today (LOD0 only), with a warning that the
  engine cannot load LOD groups from such a file. Record **engine need 15**: LOD groups from a skinned or morphed
  file. Cite it at the site. Never refuse it.
- **The collision file.** A model with a collision level gets `<stem>_collision.glb` beside the model file.
  - Its root is `<stem>_collision`, with one child per collision part (T-327's `CollisionParts`), named after the
    part, its mesh in model space at rest, with no material and no UVs.

    ```
    rover_collision.glb
    rover_collision ├ Chassis ├ Cab ├ Mast ├ Lamp ├ Wheel_FL ├ Wheel_FR ├ Wheel_RL ├ Wheel_RR
    ```

  - `replace` covers it as it covers the model file, and the answer names it.
  - A game uses `CompoundCollider` hull parts by `#<part>`, or a `MeshCollider` of the whole file (physics guide).
  - `piece` and `clips` modes write no chain and no collision file.
- **Docs:** the export section of `guide/parts.md` (resolve by keeping both sides with T-328 and T-329), and export's
  row in `guide/tools.md`. Export's description stays under the cut.
- **Tests:**
  - `server-unit`: layout planning, node names, truncation, warnings, byte-identity with no LODs.
  - `server-regression`: the written file read back through the engine (as `UvExportTests` does, no process):
    - `IModelGeometryLoader.Load` with `SplitParts` then `FindLodGroups` gives one group per kept node, levels in
      order, with no warning;
    - each level's triangle count equals `LodTriangles` for that node;
    - the collision file's nodes resolve by name, through `HullSource.ResolvePoints` (Physics package) or the
      split parse, with each part's points as `get_parts` reports them.
  - A break must be caught: a gap in the numbers (`_LOD0`, `_LOD2`), a level not at the identity, and the collision
    nodes written into the model file.

## Notes

- **Design-heavy, and decides a format a game reads**: the node layout, the truncation, and the collision file's
  name and shape. Plan Opus, as two agents: the chain, then the collision file.
- **Decided at planning** (the person, 2026-12-15):
  - a `_LODn` group per kept node, with engine need 14;
  - a separate `_collision.glb`, one node per part.
- **Decided by Waystone's filter, for the person to confirm or overturn:** truncate an empty level, and ignore LODs
  with a warning (plus engine need 15) for a skinned or morphed model.
- **Checked at planning:** Empyrean 0.129.0 groups sibling `_LODn` nodes and switches them by screen height. Scry drew
  a hand-made two-level file's LOD0 from 3 m and its LOD1 from 60 m through `"LodGroup": "models/box.glb"`. The probe
  is in `artifacts/m12-probe/` on the planning machine. No `MSFT_lod` and no node `extras` are read. SharpGLTF
  1.0.7 has no `MSFT_lod`.
- **Pins:** scenario-parts' and scenario-room's exports (no LODs) must stay byte-identical. Ask before re-taking
  any baseline.
- Runs beside T-328 and T-329. It owns `GlbParts.cs`, `GlbScene.cs`, `ExportTool.cs` and D-1's *Engine needs*.

### As built

Agent 1 (the LOD chain) and agent 2 (the collision file) both ran on Claude Opus 5.5, 2026-12-20.

**The node layout.** `GlbParts.Chained(model)` decides whether there is a chain: an LOD 1 or higher, no skeleton, and no morph targets
on any mesh an LOD draws. Then every node the file keeps (the root, named after the file; each `moves` or `keep` part; every part in
mode `scene`) has no mesh and gets children `<node>_LOD0..n` at the identity, before its child parts. A static model with LODs is
one root with its levels. Kept instances that draw the same share one glTF mesh per level. When a cut covers one instance and not
another, each gets its own.

**The truncation rule.** A group ends at the level before the first LOD at which its node draws nothing. If the node draws something at
a later LOD, that is not written. A node that draws nothing at LOD0 has no group.

**The answer**, one line, in this order after the bounds:

- `, <n> nodes, <m> of them LOD levels: '<file>' and the moving part(s) '<part>', ...`
- `; <n> LODs: LOD0 576 triangles (budget 576), LOD1 192 triangles (budget 100), LOD2 148 triangles (no budget)`
- `; <n> LOD group(s) '<file>', '<part>', ...`
- per short group: `; group 'Lamp' ends at LOD1, since it draws nothing at LOD2, and shows LOD1 from then on unless the game sets CullBelow`,
  then, when something is left out, `; what it draws at LOD3 is not written, because the engine refuses a group with a gap`
- `; no game limits` or `; limits from ...`, then `; <n> warning(s): ...`, then the baked materials when there are any
- last, `; collision <file>_collision.glb to <absolute path>[ (replaced)]: level 0, 8 part(s) '<part>', ...`

**The warnings:**

- `lods[1]: 192 triangles against a budget of 100, 92 over; cut more with define_lod or raise the budget`: the same words as `check`, from
  `LodReport.OverBudget`. A budget on LOD 0 warns with or without a chain, in modes `model` and `scene`.
- `the LOD groups are in the model's root space, so they draw the moving part(s) '<part>', ... at rest: a game that moves a part under ModelParts draws all its levels at once, overlapped` (engine need 14)
- `the model has LODs, and only LOD0 is written: the engine cannot load LOD groups from a file with a skeleton` (or `morph targets`; engine need 15)
- `the LOD group(s) '<node>', ... have more than 8 levels, the most Empyrean takes, so it will not load them as LOD groups; delete_lod the highest until LOD7 is the last`
- `collision: no part has a kept level at or below 0, so there is no collision mesh; keep_level one or choose another level` (`check`'s words); no
  collision file is written.

**The collision file** (`GlbCollision.cs`): `<file>_collision.glb` beside the model file, in modes `model` and `scene`, for a skinned model
too. Root `<file>_collision`, no mesh, with one child per collision part in the tree's order, named after the part and at the identity. Each
mesh is in model space at rest, with `POSITION` (each distinct point once) and triangles only: no normals, no UVs, no material. A part whose
kept level has no face is left out. `overwrite` covers both files: if either exists without it, neither is written. If the
second write itself fails, the error says that the model's `.glb` was written, as for the limits file.

**Engine needs 14 and 15** in D-1. They were planned as 10 and 11, then 13 and 14; M-47 landed its own 13 on `main` before this
finished. Their priorities (Medium, Low) are agent 1's.

**Answered by the person, 2026-12-20:**

1. A node dropped at one LOD and drawn again later ends its group before the gap, and the answer names the levels left out.
2. More than 8 LODs: written in full, with the warning above, never refused.
3. `render_glb` is to draw LOD0 only of a file with a chain, as T-392, after this one. Not built here. It must change the two
   sentences that say it draws every level overlapped: in `ExportTool.Reference` (`a default load, and so render_glb, merges every level into
   one overlapped mesh`) and in `guide/parts.md`, *LODs and collision*, the first `export` paragraph (`A default load, and so render_glb,
   draws every level at once, overlapped`).
4. A kept part named like a level of a kept node (`Mast_LOD7` beside a kept `Mast`) is refused, naming the part, only when there is a chain.

**Not settled by the spec, asked of nobody:**

- A collision part named `<file>_collision` is refused, by analogy with the rule on a part named like the file. The other choice is
  two nodes of one name.
- A `<file>_collision.glb` from an earlier export stays when the collision level is cleared; the help and the guide say so. The other
  choices are a warning, or deleting it.

**Pins:** none re-taken. `GlbLodTests` adds two hashes of tree exports with no LODs, taken on the code before this change.

**Not checked:**

- Nothing was drawn and no `LodGroup` scene was run (T-332). The read-back is through the engine's loader on the CPU.
- The collision file was read through the split parse and the merged load, not through the Physics package: no `HullSource`, hull or
  `MeshCollider` was made from it.
- `export` warns of faces with no UVs on the live meshes only, not on a coarse level's textured faces.
- The moving-parts warning looks at `moves` only. A `keep` part, or mode `scene` with nothing marked `moves`, gets none, though
  `ModelParts` overlaps its levels too.
- `export` does not repeat `check`'s warnings on parts a hull cannot take.
