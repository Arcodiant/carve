---
description: >-
  Refuse a T-275 flip that would leave a triangle thinner than a minimum angle, so flips on noisy fields stop making slivers
---
# T-280 — A minimum-angle guard on height-fitting flips

**Status:** Open

**Pri:** P3

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

## Goal

Height-fitting flips (T-275) stop making long, thin triangles on noisy fields.

## Scope

- In `src/Carve.Core/HeightFlips.cs`, refuse a flip whose new triangles have a smallest angle below a minimum (the
  value to be put to the person), or weigh angle against fit; keep the flip deterministic and the border rules.
- Core tests on a noise-displaced slab: the smallest angle after flips at or above the minimum; the fit no worse than
  before the flips.

## Notes

Raised in M-42 (2026-12-01): T-275's frame review saw slivers after flips on noise. The person chose to file it
off-milestone.
