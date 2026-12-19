---
description: >-
  render takes lighting: scene, which draws the model's point and spot lights with a small ambient in place of the fixed rig, and the stone room gains a ceiling lamp and a spot on its niche
---
# T-369 — render draws a model's lights

**Status:** Open

**Pri:** P1

**Milestone:** M-38

**Batch:** — (standalone)

**Depends on:** T-367, T-368

**Verify:** server-unit, server-regression, scenario-room, scenario-patina

## Goal

`render` with `lighting: "scene"` draws the model by its own point and spot lights (and a small ambient and the
sky) instead of the fixed camera-turned rig, and the stone room has a lamp and a spot that light it.

## Scope

- **The argument.** `render` takes `lighting`: `"rig"` (the default, today's ambient 0.25, directional 0.9 turned with
  the camera, and the fixed sky: every existing frame byte-identical) or `"scene"` (the model's lights, a small
  ambient and the sky's diffuse and specular, no directional). With `rig` and a model that has lights, the answer
  says `N lights not drawn; lighting: "scene" draws them`. With `scene` and no lights, the answer says so (the frame
  is drawn by the ambient and the sky alone).
- **Placement.** Each light at `Model.LightWorld`, mapped into render's `DrawnSpace` as the mesh is (centred, scaled
  by 1/radius): position and direction through the same transform, `Radius` scaled by the same factor, and the
  intensity scaled so that the light on a surface is the same at any model size (inverse square: by the square of the
  scale). Every light of the model is drawn in a part-isolated render (`part:`), in its world place, since lights
  light the scene and are not the part's geometry.
- **Units, worked by a probe first.** Before the code, a probe (kept in `artifacts/probes/t369/`) draws a grey
  quad facing a point light at known distances and intensities and measures the luma, to fit the engine's
  `PointLight.Intensity` and `Radius` to glTF candela and range: the factor from candela to the engine's intensity,
  and the radius used when a light has no range (for example where the light falls below a stated fraction of the
  ambient). The fitted rule is a rule the spec does not settle: **put it to the person with the probe's numbers
  before landing it**, then write it in the `Reference` of `render` and in CLAUDE.md's *Renders are Empyrean's*
  bullet. The `scene` ambient (proposed about 0.05) goes in the same question.
- **Engine wiring** in `Carve.Hosting`'s `RenderLights` (or beside it): `PointLight` and `SpotLight` entities
  (`InnerAngle`, `OuterAngle` in degrees, forward along local -Z), no shadows, at most 16 (T-367 refuses more, so the
  engine's 16-entry list without clustered culling holds). patina's `swatch` calls `RenderLights.Add` too: its frames
  stay byte-identical (scenario-patina).
- **Description.** `render`'s description had 77 characters to spare at planning (re-measure on `main`): move text
  to its `Reference` to fit the new argument; `HelpToolTests` holds it. `guide/asking-the-mesh.md` (render) and
  `guide/tools.md` updated.
- **Content: the lit stone room.** `samples/stone-room.carvescript` gains, at top level, as the agreed sketch (in
  M-38's file) places them: `lamp`, a warm point light hanging below the beams near (3.5, 2.4, 2.0); `niche_spot`, a
  spot from the ceiling near (5.0, 2.6, the niche's centre z) aimed by `target` at the centre of the niche's back
  wall. Work the exact places from the script (beams, niche) and write them in `RoomSpec.cs`'s spec, apart from the
  product. `samples/stone-room.carve` is re-saved (the new file version) and `RoomSpec` checks the lights by field.
  Every existing room frame is drawn with the default `rig` and stays byte-identical.
- **Frames** (`scenarios/Carve.Scenario.Room/LightsStage.cs`, one line in `RoomStages.cs`), `lighting: "scene"`:
  the shell cutaway from above and from the existing `cutaway-front` direction; the niche straight on; the same
  cutaway with the rig, for the pair. Checks, worked from the geometry by `RoomLook`'s ray test: every silhouette as
  today; the floor under the lamp brighter than the floor in the far corners by a margin the probe's rule predicts
  (stated, then checked); the niche's back wall inside the cone brighter than the wall just outside it; the luma
  spread at least `RoomLook.ContrastFloor`. A control that must fail: the same frame with the lamp deleted.
  A break table on the scenario side (`CARVE_ROOM_BREAK`: `lamp-mirrored` in x, `light-unscaled` (no drawn-space
  scale), `spot-reversed`), each shown failing.
- **Tests:** `unit` tests of the placement maths (a light under a turned parent, the scale rule at two model sizes);
  a `regression` render test: a quad lit by one point light at two model scales gives the same luma at its centre.

## Notes

- **Design-heavy** (the light units and the drawn-space rule are decided here and T-372's `render_glb` reuses them):
  Opus; plan two agents, one through the probe and the person's ruling, one after.
- Decided by the person (2026-12-18): the default stays the rig, `lighting: "scene"` draws the model's lights;
  no shadows. Every check this moves is listed and put to the person in one question (M-19's lesson) before it moves.
- Decided by the planner, a stop if wrong: lights are drawn in part-isolated renders; lit frames are checked by
  relations worked from the geometry, not by a per-pixel colour prediction under point lights.
- Runs beside T-370. Both add to `RenderSystem.cs` (lights here, draws there) and to the room script, `RoomSpec.cs`
  and `RoomStages.cs`, only adding: a conflict keeps both sides, and whoever lands second re-saves
  `samples/stone-room.carve` from the merged script with scenario-room. T-371 builds on this task's `render`
  argument and `RenderLights`.
- The frames land as goldens on the review of the agent that checks them; nothing here moves or sounds, so there is
  no real-time pass.
