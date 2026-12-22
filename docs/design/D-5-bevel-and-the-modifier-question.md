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
- `Shading.Corners` in `src/Carve.Core/Shading.cs` splits a vertex's fan only where two hard edges meet there, so a hard rim creases where it runs on into another hard edge at both ends, and a rim end with one hard edge stays joined round the other side (T-257; B-36 corrects the earlier "never creases"). The rule is Carve's own, not the engine's; M-14 owns hard and smooth edges on bevels and can change it.

**Alternatives:** a modifier kept in the file and applied on render and export, which stays editable and keeps the base mesh low-poly for LODs ([D-2](D-2-part-tree-and-hierarchical-modelling.md)).
**Would change if:** none recorded at the ruling.

### M-14's finishing rulings

**Certainty:** Leaning (the person, M-14's planning, 2026-12-15) · **Strictness:** Guideline

- **Segments, no profile:** `bevel` takes `segments` 1 to 8, a circular round with no profile argument (T-312, T-315).
- **Any vertex:** a bevel closes a corner at a vertex with any number of edges; a non-planar corner stays one n-gon (the person, 2026-12-20).
- **Inherit always:** the rims take the edge's hard or soft mark and seam at every segment count. At 2 or more segments the lines between a round's strips and its corner faces are inside one round surface, so they are never hard, whatever the marks (the person, 2026-12-20, RV-175; B-38); their seams are as before.
- **Solidify by thickness and offset, with *copy + hard lip*:** the second shell is a copy and its rim a hard lip (T-313, T-314).
- **Array not built:** instances and scripts cover it.
- **Smoothing by angle is a recipe, no argument:** `select` edges where `angle > 30`, then `mark_edges` hard with the list, in the guide and `help` (T-315). A hard rim creases where it meets another hard edge at a vertex, and stays joined at a rim end with no other hard edge (M-39's limit above). After a bevel the threshold must sit above the angle between a round's segments, the edge's turn / segments (90 / segments on a square edge, B-36), and below the sharpest edge left unbevelled: `angle > 60` holds after 3 or more segments on any edge, and after 2 only where every rounded edge is more than 60 degrees between its faces (an edge of 45 degrees turns 135, so 2 segments leave 67.5; B-45). The finished samples (`crate-bevelled`, `rover-finished`) mark every `angle > 60` edge hard after their bevels and solidify, so flat faces shade flat (the person, 2026-12-20, B-38).

**Alternatives:** a profile argument; an `angle` argument on `set_shading`; an `array` tool.
**Would change if:** agents need a non-circular profile, or a recipe proves too long to type.

## Open questions

- Subdivide: *D-6 makes it a destructive edit in M-18,* because Orcward's soft characters met this doc's *Would change if*. Bevel still comes first among the hard-surface edits.
