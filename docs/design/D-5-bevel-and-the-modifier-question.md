---
description: >-
  Whether bevel, subdivide and similar finishing edits are destructive edits or a modifier stack, and which come first
---
# D-5 — Bevel and the modifier question

**Status:** Reserved

**Raised by:** discussion of Carve against Blender MCP, 2026-11-04. Blender does bevel, subdivide, solidify and array as modifiers, and no Carve milestone covered them.

**Default firmness:** Leaning · Guideline

## Intent

Bevel is what stops a game prop looking like a grey box, and Carve has no plan for it or for the other finishing edits. This doc decides how they work: as destructive edits on the mesh like `extrude`, or as a modifier stack kept in the file and applied on render and export. It also decides which come first.

Milestone planned against this doc: [M-14](../milestones/M-14-bevel-and-finish.md).

## Decision

### Bevel comes first

**Certainty:** Leaning · **Strictness:** Guideline

Of the finishing edits, bevel is first, with control over hard and smooth edges alongside it.

**Alternatives:** subdivision first, which suits softer shapes Carve does not target.
**Would change if:** the props agents make for real games need something else first (M-8).

### A bevel is a destructive edit

**Certainty:** Leaning (M-39's planning, 2026-11-28) · **Strictness:** Guideline

A bevel changes the mesh in place, like `extrude`, and is undone with `undo`; no modifier stack is kept in the file. The person ruled it at M-39's planning by choosing a one-segment destructive bevel as M-39's new operation, written on the atomic edits ([D-8](D-8-scripts-the-call-journal-and-atomic-edits.md), *Every edit is a sequence of atomic operations*). It landed as `MeshBevel` and the `bevel` tool (T-255, T-256). A destructive edit keeps D-1's one-representation kernel and stable ids simple.

[M-14](../milestones/M-14-bevel-and-finish.md) builds segments and rounds on M-39's bevel, on the same atoms, under its own planning's rulings (2026-12-15): `segments` 1 to 8 with a circular round and no profile argument, corners at any vertex, and rims that inherit the edge's mark at every segment count.

Two facts from M-39 for M-14's bevel work:

- `Split` marks both pieces of a split edge hard or seam, even the piece next to a vertex the edit then removes, so M-39's bevel makes its split points as `Blend`s and each remnant side's mark with `EdgeFrom` (T-255). `Split` followed by `RemoveVertex` leaves a stale edge mark.
- A hard rim does not crease in smooth shading. `Shading.Corners` in `src/Carve.Core/Shading.cs` splits a vertex's fan only where two hard edges meet there, so a rim end with one hard edge stays joined round the other side (T-257). The rule is Carve's own, not the engine's; M-14 owns hard and smooth edges on bevels and can change it.

**Alternatives:** a modifier kept in the file and applied on render and export, which stays editable and keeps the base mesh low-poly for LODs ([D-2](D-2-part-tree-and-hierarchical-modelling.md)).
**Would change if:** none recorded at the ruling.

## Open questions

- Which of subdivide, solidify and array follow, and when.
- Smoothing control: *moved to [D-6](D-6-characters-rigging-animation-and-character-export.md).* Edges are marked with a tool (M-18); by angle may follow.
- Subdivide: *D-6 makes it a destructive edit in M-18,* because Orcward's soft characters met this doc's *Would change if*. Bevel still comes first among the hard-surface edits.
