---
description: >-
  ColourRule predicts low-albedo faces too dark
---
# B-8 — ColourRule predicts low-albedo faces too dark

**Status:** Open

**Severity:** Minor

**Milestone:** — (off-milestone)

## Symptom

`ColourRule.Lit` (linked from `scenarios/Carve.Scenario.Crate/ColourRule.cs` by most scenarios) predicts dark faces 3 to 4 levels below what `render` draws, against its tolerance of 2. T-94 (M-9) found it on the rover's dark grey wheels (#3C3C3C) on 2026-11-18, e.g. the face with normal (0.98, -0.2, 0) predicted (55, 58, 62) and drawn (58, 61, 66), and normal (-0.2, 0.98, 0) predicted (60, 67, 78) and drawn (64, 71, 81). Every lighter face judged was within 2. The measurements are in `G:\My Drive\artifacts\carve\M-9\T-94\ray-and-shade-diagnostic.txt`.

The person ruled at T-94 that its wheels' #3C3C3C faces are held at tolerance 4 meanwhile, with 2 everywhere else, and that the light model's miss is filed here.

## Cause

Not investigated. The fit (T-82, M-19's `scenario-sky` measurements) was made on grey, black and white, and the miss suggests a term that does not scale with albedo at low values (an ambient or specular floor, or sRGB rounding).

### A possible further cause, not proven (T-331, 2026-12-21)

A scenario that gives `ColourRule` one view direction for the whole frame misses by 2 to 3 levels on faces away from the frame's middle: the renderer lights each pixel as seen from the camera's position, also in an orthographic frame, so the sky's reflection (and the light's specular) vary across a face. In the rover's `lod2-front` (orthographic, 512) the Chassis +X face at (432, 272) is drawn (94, 113, 66); one direction predicts (93.25, 112.18, 63.49), the direction to the eye (94.11, 112.93, 65.21). T-331's scenario-local judge (`scenarios/Carve.Scenario.Lods/LodsJudge.cs`) works the reflected terms from each pixel's own direction to the eye and then every frame is within 2, with no constant fitted. This may also touch the dark wheels' miss above, which was not re-measured. Whether `ColourRule`/`PartsWorld` should take a per-pixel direction is for this bug, outside M-12.

## Fix

When fixed, take T-94's dark-wheel tolerance back to 2, and scenario-pack's dark checker cells (`PackLook.DarkCell`, 3, T-354) with it.

## Verified by
