---
description: >-
  render draws a blended material see-through, each part with blended faces drawn on its own so they sort back to front, and a masked material cut out at its cutoff; the stone room's window gets real glass and its niche a cut-out grille
---
# T-370 — render draws alpha blend and alpha mask

**Status:** Open

**Pri:** P1

**Milestone:** M-38

**Batch:** — (standalone)

**Depends on:** T-367, T-368

**Verify:** core-unit, server-unit, server-regression, scenario-room, scenario-materials

## Goal

`render` draws a `blend` material see-through and a `mask` material with holes where its alpha is below the cutoff,
and the stone room shows both: glass in its north window and a grille across its niche.

## Scope

- **Materials.** `PbrMaterials.Build` makes a `blend` material with `MaterialFlags.Blended` and the base colour's alpha
  times `Alpha` (and the texture's alpha), and a `mask` material with `AlphaCutoff` (in the opaque pass; not
  `MaterialFlags.AlphaMask`, which is a font mode). Check that `TextureUpload` keeps a base colour PNG's alpha
  channel (M-24 left "PNGs with alpha below 255" unverified): a test of an RGBA PNG's texel read back.
- **Draw order** (the person, 2026-12-18): the engine sorts blended draws back to front per draw call, not the
  triangles inside one. `render` draws each part (or, in a model with no part tree, each mesh) holding blended faces
  as a draw of its own, so the engine sorts them; everything else is drawn as today. Triangles inside one blended
  part are not sorted: say so in `define_material`'s `Reference` (a pane is flat, so it does not matter for glass).
  Every frame of a model with no blended material is byte-identical.
- **Content: generated grille texture.** `tools/Carve.SampleTextures` writes `samples/textures/grille-base.png`, an
  RGBA square grille (bars opaque dark iron, holes alpha 0), from `TextureSet.cs`'s rules (no clock, no random), kept
  pixel for pixel by `SampleTexturesTests`.
- **Content: the stone room.** In `samples/stone-room.carvescript`: the pane gets material `glass` (base `#A9D4EA`,
  alpha 0.25, `blend`, roughness 0.05) in place of its flat colour; a new part function `grille` (a thin plane across
  the niche's mouth, in the wall plane, planar UVs so a texture repeat is a few bars) with material `grille`
  (`grille-base.png`, `mask`, cutoff 0.5), placed under `shell`. The texture path is `textures/grille-base.png`,
  reaching `samples/textures/` as `barrel-textured.carve`'s do; the room scenario copies it into the run folder beside
  the script. `RoomSpec.cs` gains the grille part and both materials; `samples/stone-room.carve` is re-saved.
- **Frames that move.** The existing window frames (`room-window-from-inside`, `room-window-slant`) and any cutaway
  showing the pane change, since the glass is now see-through. Model the change first, list every check it moves,
  and put them to the person in one question before changing them (M-19's lesson). `RoomLook` learns the two rules:
  a ray through a blended face carries on and the pixel is the blend of the two predictions; a ray through the
  grille reads the texel at the hit's UV and passes through where alpha < cutoff.
- **Frames** (`scenarios/Carve.Scenario.Room/GlassStage.cs`, one line in `RoomStages.cs`), with the rig: the north
  wall from outside, straight at the window (the interior through the glass); the window at a slant from outside; the
  niche through the grille straight on and at a slant. Checks: through-glass pixels lie between the glass colour and
  the colour of what is behind, as the blend rule predicts; grille holes show the niche's back wall and bars the
  grille's colour, each pixel worked from the PNG's texels and the UVs. Breaks (`CARVE_ROOM_BREAK`): `glass-opaque`,
  `grille-inverted` (alpha read as 1 - a), `cutoff-ignored`, each shown failing.
- **Tests:** `unit` tests of the material build for each mode; a `regression` render test of two blended quads in two
  parts, one behind the other, seen from both sides: the nearer one's colour leads each time (and a break, both in
  one draw, shown failing if it does).
- `guide/materials.md`'s *Alpha* section gains the rendered result and the draw-order rule.

## Notes

- Concrete with one design choice already made (draw per part); Sonnet, but the frame work is heavy: plan the frame
  review as a second agent.
- Runs beside T-369. Both add to `RenderSystem.cs` and to the room script, `RoomSpec.cs` and `RoomStages.cs`, only
  adding: a conflict keeps both sides, and whoever lands second re-saves `samples/stone-room.carve` from the merged
  script with scenario-room.
- A tolerance or check this would loosen goes to the person rather than landing.
- T-372 needs the draw-per-part rule for `render_glb`; write it down where `render` does it.
