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

### Hand-off

Agent 1 (the LOD chain) ran on Claude Opus 5.5, 2026-12-20.

**Done**

- **The chain** (`GlbParts.cs`). `Chained(model)` is the one test for it: an LOD 1 or higher, no skeleton, and no morph targets on any
  mesh an LOD draws. `Plan` then gives each kept node children `<node>_LOD0..n`, before its child parts. Moving instances share one
  glTF mesh per level. When a cut covers one instance and not another, they draw different meshes, so each gets its own.
- **A static model with LODs** goes the same way, as one root with its levels.
- **The answer** (`DescribeChain`): each LOD's triangles and budget, the groups, and each group that ends early.
- **The warnings** (`ExportTool.LodWarnings`): over budget, in `check`'s words from T-328's uncommitted `CheckTool.cs`; moving parts
  (engine need 14); a skinned or morphed model (engine need 15). A budget on LOD 0 warns in every mode but `piece` and `clips`,
  chain or not.
- **Docs:** D-1's rows 13 and 14 (their priorities, Medium and Low, are agent 1's), `guide/parts.md`, `guide/tools.md`, and
  `export`'s description and help. M-12's citations are renumbered from 10 and 11 in a commit of their own.
- **Tests:** `GlbLodTests` and `ExportLodToolTests` (`server-unit`), `LodExportTests` (`server-regression`: the engine's read-back, and
  three broken copies caught). `GlbLodTests` holds two new hashes of tree exports with no LODs, taken on the code before this change.
  No existing pin was re-taken.

**Left for agent 2**

- The collision file, its `replace` and answer, its tests, and its docs. `LodExportTests.A_broken_copy_is_caught` already catches an
  extra node in the model file; use a real collision node there if it reads better.
- `### As built`, `cairn lint`, `finish`.
- **Just before `finish`, check that engine needs 13 and 14 are still free** on `origin/main` and the live milestone branches.
- The guide paragraph sits at the end of the parts list. T-328 opens the *LODs and collision* section: move it there once that lands.
- After rebasing on T-328, compare the over-budget wording with `check`'s as it landed.

**Open questions, none decided.** What the code does now is named in each.

1. **A node that draws nothing at one LOD and something at a later one** (dropped at LOD1, not at LOD2). The ruling covers only an
   empty tail. The code ends the group before the gap and the answer names what is left out. The other choices are to repeat the finer
   level's mesh in the gap, or to refuse. Recommended: as it is.
2. **More than 8 LODs.** The engine's `LodGroup` holds 8 levels and rejects more, so the group draws nothing. The code writes them
   without a word. Recommended: a warning in `export`.
3. **`render_glb` of a file with a chain** loads it by the default load, which merges every level, so it draws them overlapped. The
   help and the guide say so. The other choices are a warning in its answer, or to draw LOD0 only. Recommended: draw LOD0 only, as a
   task of its own.
4. **A kept part named like a level** (`Mast_LOD7` beside a kept `Mast`) is refused when there is a chain, by analogy with the rule on a
   part named like the file. The Scope does not name it.

**Not covered**

- `export` warns of faces with no UVs on the live meshes only, not on a coarse level's textured faces.
- The moving-parts warning looks at `moves` only. A `keep` part, or scene mode with nothing marked `moves`, gets no warning, though
  `ModelParts` overlaps its levels too. The Scope says "moving parts".
- Nothing was drawn. The read-back is on the CPU, and no `LodGroup` scene was run (T-332's).

**Checked:** `cairn task T-330 verify` passed at `187e71c6`: 12 suites, 0 failed, with server-unit, server-regression, scenario-parts,
scenario-export, scenario-room and scenario-replay among them. The no-LOD export pins held.
