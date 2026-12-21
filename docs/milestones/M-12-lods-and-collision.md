---
description: >-
  LODs as cuts through the part tree with per-LOD budgets and a silhouette comparison render, a collision mesh, and an LOD chain in the .glb
---
# M-12 — LODs and collision

**Status:** Active

**One-liner:** *LODs as cuts through the part tree with per-LOD budgets and a silhouette comparison render, a collision mesh, and an LOD chain in the .glb*

## What this milestone delivers

An agent gets its LODs from the part tree it built, without decimating anything. An LOD is a cut through the tree: below a depth, or at named parts, a subtree is replaced by its coarser kept level. LOD0 is the fully refined model. Each LOD has a triangle budget, and a comparison render shows an LOD against LOD0 from the same view with the silhouette difference marked, so "does it still read at distance" is measured. The collision mesh comes from the blockout, or from a level the agent marks. The `.glb` carries the LOD chain and the collision mesh in a form Empyrean loads.

Content: M-9's sample vehicle with three LODs and a collision mesh, their comparison renders, and the exported chain shown through the viewer.

Plans against [D-2](../design/D-2-part-tree-and-hierarchical-modelling.md), its LOD and collision decisions.

**Depends on:** M-3 (export) and M-9 (the part tree and its kept levels). M-3's export is single-LOD; the chain is this milestone's (the person, in discussion, 2026-11-04).

## Open at planning

- How LODs and collision are encoded in the `.glb`: `MSFT_lod`, naming conventions (`_LOD1`, `_col`) or something else. This turns on what Empyrean's `IModelLoader` reads, which has not been checked.
- Whether Empyrean switches LODs and imports collision at all, or this raises engine needs.
- How the silhouette difference is measured and drawn.
- What happens at seams, where a coarser proxy meets refined siblings.

**Decided at planning (2026-12-15).** Every ruling is the person's, each on the option recommended to them, unless it
is marked as Waystone's filter. The filter's answers stand until the person confirms or overturns them.

- **Where LODs live.** In the model: `define_lod`, `delete_lod` and `set_collision` change it, are journalled and
  replayed (D-8), and are saved in the next free Carve file version. At planning that would be 15, on M-30's 14,
  which T-265 holds uncommitted. M-13's T-320 chooses its version the same way, at dispatch.
- **Cuts.** LOD0 is the live model, with a budget only. A later LOD is a list of cuts: `{part, level}`,
  `{depth, level}` (top level is depth 0), or either of those with `drop: true`, which leaves that subtree out.
  - A covered part draws its newest kept level ≤ L, and a part with none is not drawn.
  - *Derived by the planner:* where cuts overlap, the coarsest wins. LOD numbers are contiguous, because the engine
    refuses a gap.
- **Budgets** are triangles drawn, instances counted. Going over is a warning in `check`, `get_parts` and `export`,
  never a refusal.
- **Seams.** Nothing automatic. The comparison render's lost and gained pixels show a seam, and the agent mends the
  kept level.
- **Silhouette comparison.** `render {lod: n, compare: true}` draws a triptych: LOD0, LODn, and a difference map.
  - The map is grey where both cover, red where only LOD0 covers (lost) and cyan where only LODn covers (gained).
  - The caption gives the differing pixels as a share of LOD0's silhouette, lost and gained, and the triangles
    against the budget.
  - It is measured only, with no threshold. The size stands in for the distance.
- **The `.glb` chain.**
  - Every node the export keeps gets `<node>_LOD0..n` children, at the identity, which Empyrean 0.129.0 groups as a
    LOD group.
  - A model with moving parts warns, under **engine need 14** (LOD groups that move with their part under a split
    load). Until then a `LodGroup` scene draws the model at rest with its levels switching, and `ModelParts` draws
    the levels overlapped.
  - *Waystone's filter:* a kept node that draws nothing at an LOD ends its group at its last level that draws
    something.
  - *Waystone's filter:* a skinned or morphed model with LODs exports LOD0 only, with a warning, under **engine
    need 15**.
  - 2026-12-20: engine needs 10 to 13 were taken by the time T-330 landed (13 by M-47), so the two needs are 14 and 15.
- **Collision.**
  - The blockout or a marked level (`set_collision`) is exported to a separate `<stem>_collision.glb`, one node per
    part (instances included), in root space at rest.
  - `check` warns of a part a hull cannot take: one that is not convex, has more than 256 points, or has fewer than
    4 points off one plane.
- **Content.** The rover is refined to level 2 as `samples/rover-lods.carve`. `samples/rover.carve` is untouched.
  - *Waystone's filter:* LOD2 drops the Lamp.
- **Acceptance.** There is an acceptance round, split into the round and its checks (T-333), then the run (T-334).
- **Order.** M-12 starts after M-30 has landed on `main`, since both touch `CarveFile.cs`, render and export. It does
  not run alongside M-13 either, whose T-320, T-322 and T-323 touch the same files.
- **Checked at planning, not left to a task:**
  - The pinned Empyrean 0.129.0's Geometry and Graphics docs: sibling `<stem>_LOD0..n` nodes are grouped
    (`ParsedParts.FindLodGroups`, `ModelLoadOptions.LodGroups`, `"LodGroup": "models/x.glb#stem"`), each level in
    root space, switched by screen height (0.5, then halving). There is no `MSFT_lod`, and node `extras` are not
    read. A split load refuses skinned, morphed and mirrored files. `ModelParts` draws `_LODn` nodes as parts.
  - Physics: colliders take a node by exact name (`file.glb#node`), in root space. A proxy inside the visual file is
    drawn too. A hull holds at most 256 points.
  - Scry drew a hand-made file's `Box_LOD0` from 3 m and `Box_LOD1` from 60 m through a `LodGroup` scene. The probe is
    in `artifacts/m12-probe/`.
  - SharpGLTF 1.0.7 has no `MSFT_lod`.

**The agreed sketches.**

```
COMPARISON   render {lod: 1, compare: true, size: 512}
+--------------+--------------+--------------+
|   LOD0       |   LOD1       |  difference  |
|  (shaded)    |  (shaded)    | grey  both   |
|              |              | red   LOD0 only (lost)
|              |              | cyan  LOD1 only (gained)
+--------------+--------------+--------------+
1536x512, view front, lod 1 against lod 0,
silhouette 312 of 18,420 px differ (1.69%): 280 lost, 32 gained; 608 triangles (budget 700)

THE ROVER'S LODS   (samples/rover-lods.carve; triangle counts are estimates, worked exactly by T-331)
LEVEL 2 (new, live): Wheel_FL 24-sided, hub boss + lug ring; Cab side windows on +Z and -Z
LOD  cuts                               Chas Cab Mast Lamp Whl   tris~  budget
0    live                               L0   L2  L0   L1   L2    1,250  1,500
1    Axle_F, Axle_R → L1                L0   L2  L0   L1   L1      610    700
2    depth 0 → L0, Lamp dropped         L0   L0  L0   —    L0      148    200

GLB          rover-lods.glb
rover-lods ├ rover-lods_LOD0..2   (Chassis + Cab)
           ├ Mast ├ Mast_LOD0..2  (Mast + Lamp; Mast only at LOD2)
           ├ Wheel_FL ├ Wheel_FL_LOD0..2   ┐ one glTF mesh per level,
           └ Wheel_FR / RL / RR (the same) ┘ shared by the four wheels
COLLISION    rover-lods_collision.glb (level 0)
rover-lods_collision ├ Chassis ├ Cab ├ Mast ├ Lamp ├ Wheel_FL ├ Wheel_FR ├ Wheel_RL ├ Wheel_RR
```

**Order.**

| Wave | Task | Kind | Depends on | Owns |
|---|---|---|---|---|
| 1 | T-327 the Core, the file | design-heavy (format, Core API) | T-265 (M-30) | `Lod.cs`, `Model.cs`, `CarveFile.cs` |
| 2 | T-328 the tools, `get_parts`, `check` | — | T-327 | `LodTools.cs`, `CheckTool.cs`, `guide/parts.md` section |
| 2 | T-329 render `lod` and `compare` | design-heavy (mask draw) | T-327 | `RenderTool.cs`, render files |
| 2 | T-330 the chain and the collision file | design-heavy (a format a game reads) | T-327 | `GlbParts.cs`, `GlbScene.cs`, `ExportTool.cs`, D-1's engine needs |
| 3 | T-331 the rover's LODs and scenario-lods | content, many frames | T-328, T-329 | `scenarios/Carve.Scenario.Lods`, `RoverLodsSpec.cs`, `samples/rover-lods.carve` |
| 3 | T-333 the acceptance round and its checks | — | T-328, T-329, T-330 | `scripts/lods-round/`, `tests/Carve.LodsAcceptance.Tests` |
| 3 | T-392 `render_glb` draws LOD0 (added 2026-12-20, the person) | — | T-330 | `render_glb` and `GlbScene.cs` |
| 4 | T-332 the chain in the viewer and Scry | game-side proof | T-330, T-331 | the viewer's `--lod`, `tests/Carve.LodsLoad.Tests`, `run-lods-scenario.ps1` |
| 5 | T-334 the acceptance run | a real run | T-331, T-332, T-333, T-392 | the rounds |

All three wave-2 tasks add rows to `guide/tools.md` and paragraphs to `guide/parts.md`'s *LODs and collision*. Each
resolves those files by keeping every side.

## Required tasks

- [ ] [T-327](../tasks/T-327-lods-and-the-collision-level-in-the-core-carve-file-version-15.md) — A model holds LODs as cuts through its part tree (a part or a depth to a kept level, or a part dropped), each with a triangle budget, and the level its collision mesh comes from, saved in the next free Carve file version
- [ ] [T-328](../tasks/T-328-define-lod-delete-lod-and-set-collision.md) — Agents define and delete LODs and mark the collision level through the tools, and get_parts and check report each LOD's triangles against its budget and every collision part a hull cannot take
- [ ] [T-329](../tasks/T-329-render-an-lod-and-the-silhouette-comparison.md) — render draws an LOD, and with compare draws LOD0, the LOD and their silhouette difference side by side, with the share of pixels lost and gained in the caption
- [ ] [T-330](../tasks/T-330-the-lod-chain-and-the-collision-file-in-export.md) — export writes each kept node's LODs as sibling <node>_LODn nodes that Empyrean loads as LOD groups, and the collision level as <stem>_collision.glb, one node per part
- [ ] [T-331](../tasks/T-331-the-rover-s-lods-through-the-tools-and-their-scenario.md) — The rover refined to a third level through the tools, given three LODs within budget and its blockout as collision, and seen at every LOD and in comparison renders, saved as samples/rover-lods.carve
- [ ] [T-332](../tasks/T-332-the-rover-s-lod-chain-in-the-viewer-and-the-game.md) — The rover's LOD chain and collision file exported, each level drawn by the viewer through the engine's LOD group load, and Scry scenes that place the groups at three distances
- [ ] [T-333](../tasks/T-333-lods-acceptance-round-and-its-checks.md) — A round folder, brief and checks by numbers for a fresh agent who gives a part tree three LODs within budget and a collision mesh, with the checks shown failing broken copies
- [ ] [T-334](../tasks/T-334-lods-acceptance-run.md) — Fresh agents, given only the tools and help, give a part tree three LODs within budget and a collision mesh and export the chain, and the round is checked and reviewed
- [ ] [T-392](../tasks/T-392-render-glb-draws-lod0-only-of-a-file-with-an-lod-chain.md) — render_glb draws only LOD0 of an exported file that carries an LOD chain, where today it draws every level on top of the others
- [ ] [B-49](../bugs/B-49-the-lods-acceptance-round-s-start-model-has-its-hut-inside-out-at-level-0.md) — the acceptance start model's Hut inside out at level 0: fixed and the rounds run again (the person, 2026-12-21)

## Retrospective
