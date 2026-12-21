---
description: >-
  The CRT face's bulge and the key top's dish are made visible in scenario-cuts' frames, by a glossy highlight, a normals frame or a clearer profile, each worked from the geometry
---
# T-393 — Make the bulge and the dish legible in the Cuts frames

**Status:** In Progress

**Pri:** P1

**Milestone:** M-45

**Batch:** — (standalone)

**Depends on:** T-359

**Verify:** scenario-cuts

## Goal

A person looking at M-45's frames, without numbers, sees that the CRT glass bulges outward and that the key top is
dished inward. Today every pixel check passes, but in the shaded and profile frames the 4 mm bulge and the 0.7 mm
dish are nearly invisible: dark glass on a dark background, and slopes under 11°. A fresh frame reviewer and the
person (Waystone review, 2026-12-21, rejected) both found the frames unconvincing. The person's suggestions: "some
sharp specular option", or rendering normals.

## Scope

- **Try these, and keep what makes the curvature plain:**
  - **A glossy surface.** A material on the glass (and on the key top) with low roughness, if Carve's materials
    (`define_material`, `set_material`) give a sharp specular highlight that bends across the curved face in
    `render`'s shaded look. Real CRT glass is glossy, so this is also truer content. If the samples change, rebuild
    them (`CARVE_WRITE_BULGE_SAMPLES=1`) and keep `BulgeSamplesTests` passing.
  - **A `normals` frame** of each piece (`render` mode `normals`), where the facing colour changes across the
    curved face.
  - **A clearer profile**: an edge-on view where the arc stands against a contrasting background, or a contrasting
    band behind the key's grazing view.
- **Each new or changed frame is worked from the geometry**, with T-358's helpers (`BulgeProbes.cs`, `CutsChecks.cs`)
  and the colour rule. A highlight is predicted from the material's parameters, not fitted. Each new check gets a
  break (`bulge-*` and `dish-*` under `CARVE_CUTS_BREAK`) shown failing in the stage's break table, and a flat-face
  control that must fail.
- **A legibility check in numbers where one can be stated**: for example, the spread of predicted colour across the
  curved face against a flat face's, so a frame that shows no curvature fails.
- **Docs**: the `Carve.Scenario.Cuts` row in `CLAUDE.md`. If the samples' content changes (a material), also
  `guide/meshes-colours-and-surfaces.md`'s `bulge` bullet.
- **Time**: scenario-cuts stays under two thirds of its 300 s timeout (about 141 s now). Ask before splitting it or
  raising the timeout.

## Notes

- **Ask, don't land.** A changed tolerance, contrast floor, wireframe rule or colour limit goes back to the person.
  So does a change to the agreed sketch's sizes or colours. A material on the glass adds to the sketch rather than
  changing it, but say so in `### As built`.
- **The person judges legibility.** Before `finish`, send the before and after frames to the person with Waystone's
  review tool.
- Added mid-milestone by the orchestrator on the person's rejection of the frames (2026-12-21).
