---
description: >-
  patina's blend node and carve's layers take mode overlay
---
# T-272 — Overlay blend mode

**Status:** Open

**Pri:** P3

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** T-267

**Verify:** patina-unit, graphs-unit, server-unit

## Goal

patina's `blend` node takes `mode: "overlay"`, and so does a carve layer (M-30).

## Scope

- `src/Patina.Graphs/Nodes/BlendNode.cs`: `overlay`, with the standard formula on values 0 to 1, per channel, held by
  hand-worked texels and a table of broken copies. Every committed sample's PNGs are unchanged.
- carve's layer modes (M-30's `MaterialLayer.Mode`, `define_layer`'s schema and text) take it.
- **README**: the mode lists.

## Notes

- The person's answer at M-30's planning (2026-12-01): the seven modes ship in M-30, and overlay and screen come as
  later blend-mode tasks. Off-milestone, after M-30 lands.
- Check `blend`'s and `define_layer`'s descriptions against the cut (`NodeToolTests`, `HelpToolTests`).
