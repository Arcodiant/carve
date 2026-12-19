---
description: >-
  RV-165 fixes in the flatten, masks, bake cache and Core
---
# B-29 — RV-165 fixes in the flatten, masks, bake cache and Core

**Status:** In Progress

**Severity:** Major

**Milestone:** M-30

**Verify:** graphs-unit, graphs-regression, core-unit, server-unit, scenario-layered

## Symptom

The findings of [RV-165](../reviews/RV-165-review-of-m-30.md) in the flatten, the masks, the bake cache, the
render layer view's snapshot and the Core's kept-level face masks: every finding under *the Graphs and the bake
cache* and *the Core and the Carve file*, the first (render's layer look on one model, bake of another) and the fifth
(kept levels keep their face masks) under *the MCP tools*, and the fourth and fifth (the narrowed mid-plank sets, the
crate-planks normal's wrap exemption) under *the whole diff*.

Two rules changed by the person (2026-12-19):
- The flatten size is the largest of every graph `size` in the stack **and every base PNG slot's width**, else 1024.
- Past its padding a faces, group or material mask term reads **0**, not 1; a breakup-only mask still tiles as
  evaluated.

## Cause

## Fix

## Verified by
