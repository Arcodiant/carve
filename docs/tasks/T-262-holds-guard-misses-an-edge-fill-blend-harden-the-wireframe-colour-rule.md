---
description: >-
  Holds' guard misses an Edge/Fill blend: harden the wireframe colour rule
---
# T-262 — Holds' guard misses an Edge/Fill blend: harden the wireframe colour rule

**Status:** Open

**Pri:** P2

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

## Goal

`ShapesChecks.Holds` (scenario-shapes) must fail a highlighted stretch drawn in plain Edge white, whatever the pixel blend, not only because the renderer's anti-aliased values happen to avoid grey about 158 to 166. An Edge (237, 237, 237) / Fill (85, 87, 89) 50/50 blend, (161, 162, 163), is nearest Orange (squared gap 15,468, against 16,877 to Edge and to Fill), so a lit stretch drawn plain passes when any pixel in its window lands in that band. History: the colour rule took five rounds (Shed's `Line`, a 5-px axis skip, a per-fifth skip, an 11.8 degree angle skip, the presence rule `Present`, the nearest-Orange `Hued`, then the three-way `Holds`); the `highlight` break fails 192 checks (152 in `wheel-wireframe`, 40 in `barrel-wireframe`) only because the closest pixels are about (182, 183, 183). Found in RV-113; the rule was left as the filter's answer. See the `shortcut:` comment in `ShapesChecks.Holds` and T-215's As built.

## Scope

Harden `Holds` so a blend of Edge and Fill cannot count as Orange (for example a margin on the Orange gap, or requiring the pixel to be nearer Orange than the Edge-to-Fill line), then re-run `scenario-shapes` and the `highlight` break and confirm every real highlighted stretch still passes and the 12 plain stretches that once failed still pass. Out of scope: `Present`, other scenarios' line rules. Needs the person to confirm the rule before it changes.

## Notes

- Also, from RV-115 (2026-11-30): T-215's `### As built` line 80 numbers its guards (1), (2), (4), (3); put the shortcut note after guard (3), or renumber, when this task next edits that note.
