---
description: >-
  render_glb draws only LOD0 of an exported file that carries an LOD chain, where today it draws every level on top of the others
---
# T-392 — render_glb draws LOD0 only of a file with an LOD chain

**Status:** In Progress

**Pri:** P1

**Milestone:** M-12

**Batch:** — (standalone)

**Depends on:** T-330

**Verify:** server-unit, server-regression, scenario-export, scenario-parts, scenario-orcward, scenario-replay

## Goal

`render_glb` shows a file with an LOD chain as LOD0, the model as a game draws it up close, so an agent that checks its
own export sees the right picture.

## Scope

- **A file with LOD groups** (sibling `<stem>_LOD0..n` nodes, as T-330 writes them and Empyrean groups them) is drawn
  with each group's level 0 only. Nodes in no group are drawn as now. Find the groups by the engine's own rule
  (`FindLodGroups` or the load option for it), not by a name pattern of Carve's.
- **The caption or answer says** that the file has a chain and that LOD0 is drawn, and its counts are of what is drawn.
- **A file with no group** is drawn byte for byte as today, and its answer is unchanged.
- **Docs:** the sentences T-330 wrote saying the levels overlap (its `### As built` names them), in `render_glb`'s help
  and the guide, now say LOD0 is drawn. The `guide/tools.md` row if it says otherwise.
- **Tests:**
  - `server-regression`: a model with a chain, moving parts and an instance, exported and drawn by `render_glb`, matches
    `render` of the live model at rest by the comparison rule already in use, from two directions; the same frame made
    with every level drawn must fail it.
  - `server-unit`: the answer with and without a chain.

## Notes

- **Added mid-milestone by the person** (2026-12-20), from T-330's first half: `render_glb` uses the engine's merged load,
  which draws every level overlapped. It lands before T-334's run, since a fresh agent may check its export with it.
- LOD0 only. No argument to choose a level: nobody has asked for one, and `render {lod}` draws the others.
- **Not design-heavy.** Plan Sonnet, one agent.
- **Pins:** every existing `render_glb` frame. Ask before re-taking any.

### As built

Ran on Claude Sonnet 5.5, 2026-12-20.

`GlbScene.Prepare` first runs `LodChain.Strip` (in `GlbScene.cs`): a split parse of the file, `FindLodGroups` (the engine's own rule), and every level node above LOD0 of a group loses its mesh in a SharpGLTF copy of the file, which is then loaded by the same merged load as before. So the nodes in no group, materials, mipmaps and framing are as they were. A file with no group (including a skinned one or one with morph targets, which refuse a split parse) is drawn from its own bytes, the same array, and its answer is unchanged. With a chain the caption ends `; the file has an LOD chain (<n> LOD group(s)), so LOD0 of each is drawn and the counts are of what is drawn`, and the vertex and triangle counts are of the stripped file. A gapped set that the engine leaves out of its groups (with a warning) is drawn as before, every node of it.

Docs changed: `render_glb`'s description, and the two sentences of T-330 (`ExportTool.Reference`; `guide/parts.md`, *LODs and collision*). `guide/tools.md`'s row said nothing against it.

Tests: `RenderGlbLodChainTests` (server-unit, no GPU): the rover's chain gives 6 groups and 576 triangles, the plain rover 0 groups and its own bytes. `RenderGlbLodChainFrameTests` (server-regression): two boxes with moving parts and an instance, whose LOD2 sticks out, exported, drawn by `render_glb` from `+z` and `front` match `render` of the live model (at most 0.5 % of pixels past 8/255), and a copy of the file with its `_LOD` nodes renamed (every level overlapped, as `render_glb` drew before) differs by more. The rover's own levels sit inside LOD0, so overlapped it is hard to tell from LOD0 (0.07 % at most); that is why the boxes. No existing frame was re-taken.
