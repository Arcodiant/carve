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
