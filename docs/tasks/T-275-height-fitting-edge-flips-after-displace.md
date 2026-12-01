---
description: >-
  Choose each triangle pair's diagonal by height error so ridges and valleys run along edges instead of a lattice staircase
---
# T-275 — Height-fitting edge flips after displace

**Status:** In Progress

**Pri:** P2

**Milestone:** M-42

**Batch:** — (standalone)

**Depends on:** T-274

**Verify:** core-unit, server-unit, scenario-cuts

## Goal

A feature that crosses the triangulation at an angle (a ridge, a valley, a crease) follows mesh edges after
displacement instead of zig-zagging across the lattice, with no vertex added.

## Scope

- After displacement, for each pair of selected triangles sharing an interior edge whose four corners form a convex
  quad in the face's plane, keep the diagonal whose two triangles fit the field better: sample the field inside the
  quad (at least the two diagonals' midpoints and the four candidate triangles' centres) and compare each pair of
  triangles with it. Repeat until no flip improves the fit. This is data-dependent triangulation (Dyn, Levin and
  Rippa, 1990).
- Never flip a border edge of the selection, a hard edge, a seam, or an edge between faces of different colour,
  material or group (D-9, Invariant for the border). A flip keeps both face ids (one on each new triangle) and the
  corner values (UVs) by vertex, as `EditProvenance` does for `tessellate`.
- Reached as D-9's answer puts refinement (on by default with `refine`, or an argument of its own if the person
  rules so); one edit, one undo step. Deterministic.
- Content: the Cuts stage from T-274 gains the diagonal ridge before and after flips, in the wireframe. Tool
  description, `help` reference and `README.md` updated.
- Core tests on M-42's fixture: no edge crosses the ridge where a flip could put it along the ridge; the error
  against the field is no worse than before the flips; neighbours unchanged; closed mesh.

## Notes

Raised in a discussion with the person on 2026-12-01. It is the cheap fix for the jagged edges: no vertices added,
and it works on any triangulated region.
