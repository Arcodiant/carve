---
description: >-
  render takes an environment, a named sky (default, studio, dusk) or one given by its colours and sun, that lights the model and that polished and metal surfaces reflect; the stone room's floor is polished
---
# T-371 — An environment for render

**Status:** Open

**Pri:** P1

**Milestone:** M-38

**Batch:** — (standalone)

**Depends on:** T-369, T-370

**Verify:** server-unit, server-regression, scenario-room, scenario-sky, scenario-patina

## Goal

An agent picks the environment a render is lit by and reflects, per call, and the stone room's polished floor reads
as polished: its lamp's highlight and the sky's sheen in it.

## Scope

- **The argument** (the person, 2026-12-18: per render call, not saved, not exported; presets and a custom sky).
  `render` takes `environment`: `"default"` (today's `ProceduralSky.Default`: every existing frame byte-identical),
  `"studio"` (a neutral grey gradient with a bright sun), `"dusk"` (a warm low sun, a darker zenith), or an object
  `{zenith, horizon, ground, sun_direction, sun_colour, sun_intensity}` (colours `#RRGGBB`, the rest as
  `ProceduralSky` takes them). It lights both `rig` and `scene`. The background stays `RenderComposition.Background`
  (no `SkyboxStage`).
- **Engine wiring.** `RenderSky` builds the sky from the argument; the specular probe is rebaked
  (`IReflectionProbes.Rebake`) only when the environment differs from the last render's, and the cost of a rebake is
  measured and written in the As built. patina's `swatch` keeps `default` (scenario-patina byte-identical), and the
  Sky scenario's measurements of `default` hold (scenario-sky).
- **Preset numbers.** Pick `studio`'s and `dusk`'s colours and sun, show them on a metal sphere and a rough sphere
  (frames for the review), and write them in `render`'s `Reference`.
- **Description.** Move text from `render`'s description to its `Reference` to fit the argument (re-measure after
  T-369); `HelpToolTests`, `guide/asking-the-mesh.md`, `guide/tools.md`.
- **Content: the polished floor.** In `samples/stone-room.carvescript`, the floor tile gets material `polished-stone`
  (base `#55575B`, metallic 0, roughness about 0.15). The existing frames showing the floor move under the rig: model
  the change, list every check it moves and put them to the person in one question before changing them (M-19).
  `RoomSpec.cs` and `samples/stone-room.carve` updated.
- **Frames** (`scenarios/Carve.Scenario.Room/EnvironmentStage.cs`, one line in `RoomStages.cs`):
  - the floor close, from a low slant toward the lamp, `lighting: "scene"`, under `default`, `studio` and `dusk`:
    the lamp's highlight falls where the mirror point of the lamp toward the camera lies on the floor plane (worked
    from the geometry; the brightest floor pixel within a stated distance of it), and the floor's mean hue follows
    the environment (dusk's R/B above studio's);
  - the finished room, `lighting: "scene"`, `environment: "dusk"`: the north wall from outside at the window (the lit
    interior through the glass, the sky in the pane), the cutaway from above, the niche through the grille;
  - checks by relations worked from the geometry, as T-369's; breaks (`CARVE_ROOM_BREAK`): `env-ignored` (always
    default), `floor-rough` (roughness 1, no highlight), each shown failing.
- **Tests:** `unit` tests of the argument's parse and refusals; a `regression` test that a metal sphere's frame under
  `dusk` differs from `default` and a rough grey one's differs less.

## Notes

- Concrete on T-369's wiring (Sonnet); the preset numbers are taste, so they land on the person's review of the
  frames.
- The environment reflects as a sky: inside the room, the floor reflects the sky probe, not the walls (no traced or
  screen-space reflection in Carve's pipeline). Say so in `render`'s `Reference`; it is not a fault.
- T-372 gives `render_glb` the same `environment` and `lighting` arguments: keep the parse in one place both tools can
  call.
- The frames land as goldens on the review of the agent that checks them.
