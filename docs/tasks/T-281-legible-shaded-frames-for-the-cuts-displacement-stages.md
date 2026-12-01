---
description: >-
  The shaded frames of M-42's Cuts stages (refine, decimate, feature) are pale on pale and do not show their before/after difference; give them contrast
---
# T-281 — Legible shaded frames for the Cuts displacement stages

**Status:** Open

**Pri:** P3

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

## Goal

The shaded frames of M-42's Cuts stages show what their stage is about: relief, and the difference between before and after.

## Scope

- `refine-uniform-shaded`, `refine-refined-shaded`, `decimate-shaded`, `feature-without-shaded` and `feature-with-shaded`
  (`RefineStage.cs`, `DecimateStage.cs`, `FeatureStage.cs`): a darker or contrasting colour on the displaced group, a
  lower view or light, or a larger amount, so the relief and the difference read at 512 px. Their pixel checks are kept.
- A subagent's frame review of the changed frames.

## Notes

Found by M-42's whole-milestone frame check (2026-12-01): all five are pale on pale. The person chose to go with M-42
and file this.
