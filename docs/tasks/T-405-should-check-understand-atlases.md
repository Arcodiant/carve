---
description: >-
  Whether patina's check should ignore texels outside an atlas's cells and skip the tiling rule on an atlas; keycaps.texgraph is the repro
---
# T-405 — Should check understand atlases

**Status:** Open

**Pri:** P2

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

## Goal

Decide whether `check` should understand an atlas: ignore the texels outside its padded cells, and skip
`does-not-tile` on an output an atlas feeds.

## Scope

- Repro: `check` on `samples/graphs/keycaps.texgraph` (T-400) gives three problems. They are base-colour-range on
  base_colour (59% of texels are the black gutter, 0 by M-49's ruling) and does-not-tile on base_colour and on
  roughness. `CheckSamplesTests.The_keycaps_atlas_raises_exactly_its_three_problems` pins them today.
- If the rules change, drop that pin and the atlas skip in `CheckSamplesTests.SampleGraphs`.

## Notes

- Filed by T-400 on Waystone's filter's ruling (2026-12-23), not the person's. Changing check's rules is for the
  person to plan.
