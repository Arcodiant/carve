---
description: >-
  Point and spot lights and an environment in render, lights and alpha blend and mask in the exported .glb
---
# M-38 — Light and glass

**Status:** Planned

**Depends on:** M-30 and M-11 (each touches materials or adds a Carve file version, so M-38 starts after both have landed). M-22 was dropped at planning (the person, 2026-12-18).

**One-liner:** *Point and spot lights and an environment in render, lights and alpha blend and mask in the exported .glb*

## What this milestone delivers

An agent lights a scene and gives it glass, and sees both in Carve's own render.

- Point and spot lights in the model: placed, named, saved in the Carve file, drawn by `render`, and exported as glTF `KHR_lights_punctual`.
- An environment for `render` that a polished or metal surface can reflect.
- Alpha blend and alpha mask on a material, drawn by `render` and exported as glTF `alphaMode` and `alphaCutoff`.

Content: the stone room's window with real glass and a light inside, its polished floor reading as polished; a cut-out material (a grille or leaves) for the mask.

## Estimated size

About **6 tasks**:

1. Lights in the Core and the Carve file (a new file version), with their tools.
2. Lights in `render`.
3. The environment.
4. Alpha on a material, in `render`.
5. Lights and alpha in export, read back.
6. The lit room's scenario, and acceptance.

## Why

The stone-room project's feature request (2026-11-22, items 5 and 6). Its window glass had to be an opaque, faintly glowing pane, and its polished floor barely read as polished with nothing to reflect.

## Open at planning

- ~~**Alpha the engine does not read.** M-7 left materials opaque because Empyrean's loader reads no `alphaMode` (D-1, engine need 7, Low). Does Carve write alpha for other consumers, raise the engine need, or both? The person's call.~~
- ~~Does the engine's loader read `KHR_lights_punctual`? If not, the same question.~~
- ~~Renders are Empyrean's with a fixed sky (D-1, D-6): an environment an agent can change is a change to that rule. Is it per render call, or part of the model?~~
- ~~`render_glb` must agree with `render` under D-6's frame rule with lights and alpha in the file.~~
- ~~Draw order for blended faces.~~
- ~~This milestone adds a Carve file version. So do M-29, M-35 and M-37: none of them runs beside another.~~

All answered below.

**Decided at planning (2026-12-18).**

By the person, each put to them with a recommendation:

- **Alpha and lights the engine does not read: write both, record the needs.** Export writes glTF `alphaMode`,
  `alphaCutoff` and `KHR_lights_punctual` for any consumer. Engine need 7 (alpha) is raised from Low to Medium, and a
  new need 12 (lights) is recorded: pre-drafts `docs/engine-needs/gltf-alpha-mode.md` and
  `docs/engine-needs/gltf-lights-punctual.md`, not filed (the person files them).
- **`render_glb` reads alpha and lights from the `.glb`'s JSON itself**, marked interim until those needs land, so
  D-6's frame rule holds between `render` and `render_glb` with lights and alpha in the file.
- **The environment is per render call**: `environment` on `render` (and `render_glb`), not saved and not exported.
  It is `default` (today's sky, every existing frame byte-identical), the presets `studio` and `dusk`, or a custom
  sky `{zenith, horizon, ground, sun_direction, sun_colour, sun_intensity}`. The background stays slate.
- **Lighting: the rig by default.** A plain `render` draws today's rig and does not draw the model's lights (the
  answer says so). `lighting: "scene"` draws the model's lights, the environment and a small ambient. No existing
  check moves.
- **A light is its own list on the model**, with an optional parent part: `define_light` (add or replace by name) and
  `delete_light`, listed by `get_parts`. Intensity is in glTF's units (candela). It is not a kind of part.
- **No shadows.** At most 16 lights a model, the engine's limit without clustered culling.
- **The content changes the stone room itself** (its script and `samples/stone-room.carve`), as sketched below.
  Existing frames keep the rig. Checks that move because the glass and the floor become materials are put to the
  person before they move.
- **M-22 is dropped as a dependency.** The lit room is seen in cutaways and through its window.
- **The layout as sketched below.**
- **The grille's texture is a generated RGBA PNG**, from `tools/Carve.SampleTextures`. A patina opacity output is left
  for later, off-milestone.
- **Blended draw order: one draw per part with blended faces**, sorted by the engine. Triangles inside one part are
  not sorted.

By Waystone's filter, not the person, to be confirmed or overturned by them:

- **Acceptance is a fresh-agent round on T-287's and T-296's pattern (T-373).** The scenario's `render_glb`
  comparison stays as well.

By the planner, recorded in the tasks' Notes, each a stop if it proves wrong:

- Alpha is a separate `alpha` field, not an `#RRGGBBAA` colour.
- Angles are stored in degrees and converted to radians on export.
- Every light is drawn in a part-isolated render.
- Lit frames are checked by relations worked from the geometry, not by a per-pixel colour model under point lights.
- `define_light` is refused inside a part function body.

Checked at planning (2026-12-18):

- **Engine 0.129.0 (the pinned version), and the docs up to 0.140.0.**
  - The renderer has `PointLight`, `SpotLight` (half-angles in degrees, forward -Z), `EnvironmentLight`,
    `ProceduralSky`, `MaterialFlags.Blended` (sorted per draw call) and `Material.AlphaCutoff`.
  - Without clustered culling, a surface shades only 16 lights. Shadows need stages Carve does not compose.
- **Loader probe** (`artifacts/probes/m38/`): a `.glb` with `BLEND` (alpha 0.4), `MASK` (cutoff 0.5), a point light
  and a spot light.
  - It loads with no warning through `IModelGeometryLoader.Load` and `Parse`, both default and `SplitParts`.
  - `BaseColor` keeps the 0.4, but the mode, the cutoff and both light nodes are lost.
  - SharpGLTF 1.0.7 writes all of them natively.
- **Tool descriptions** (the published carve): `define_material` 3,678 and `render` 3,609 of 3,686. Both must move
  text into `help` to take new arguments.
- **Carve file versions.** 13 is the highest on `main`. M-30's T-265, M-11's T-337 and M-12's T-327 each claim one,
  so T-367 takes the next free version at dispatch.

Agreed sketch:

```
PLAN (looking down, y up out of the page). Interior x 0..6, z 0..4, 3.0 high.
                    north (z = 0)
        x=0     window_north (GLASS, blend)        x=6
   -----+=========[ ~~~~~~~~ ]=========================+-----
        |                                              |
        |                                              |  niche_east
 door   |                 * LAMP (point)               | ┌──┐  back wall lit by
 west   |                   ~(3.5, 2.4, 2.0)           |#│  │<-- SPOT from ceiling
 (x=0)  |         polished floor (96 tiles)       S -->|#│  │  ~(5.0, 2.6, mid-niche)
        |         lamp's highlight pool here           |#└──┘
        |                                              | #  = GRILLE (mask)
        |                                              |      across the niche mouth
   -----+==============================================+-----
                    south (z = 4)

NEW FRAMES (new stages in scenario-room, lighting: "scene")
 1 cutaway from above (part shell): lamp pool on the floor, spot on the niche
 2 outside the north wall, straight at the window: lit interior seen through glass
 3 window at a slant from outside: glass tint + sky reflection on the pane
 4 floor close, low slant toward the lamp: specular highlight + environment sheen
 5 niche through the grille, straight on and at a slant: lit back wall through the holes
 6 frames 2 and 5 again with the default rig (alpha without model lights)
 7 render_glb of 1, 2 and 5 against render under D-6, with a control that must fail
```

**Order.**

| Wave | Task | Kind | Depends on | Files it owns |
|---|---|---|---|---|
| 1 | T-367 lights and alpha in the Core and the file | format, design-heavy (Opus, two agents) | — | `Light.cs`, `Material.cs` alpha, `Model.cs` lights, `CarveFile.cs` |
| 2 | T-368 define_light, delete_light, alpha on define_material | concrete (Sonnet) | T-367 | `LightTools.cs`, `MaterialTools.cs`, `get_parts` lights, `guide/parts.md`, `guide/materials.md` |
| 3 | T-369 render draws lights; the room's lamp and spot | design-heavy (Opus, two agents) | T-367, T-368 | `RenderLights`, `render`'s `lighting`, `LightsStage.cs` |
| 3 | T-370 render draws alpha; the room's glass and grille | concrete, heavy frames (Sonnet, a review agent) | T-367, T-368 | `PbrMaterials.cs`, blended draws, `grille-base.png`, `GlassStage.cs` |
| 4 | T-371 the environment; the polished floor | concrete (Sonnet) | T-369, T-370 | `RenderSky`, `render`'s `environment`, `EnvironmentStage.cs` |
| 5 | T-372 lights and alpha in export; render_glb reads them | concrete, heavy frames (Sonnet, a review agent) | T-371 | `GlbExport`, `GlbParts`, `render_glb`, `tests/Carve.RoomLoad.Tests` |
| 6 | T-373 acceptance round | round (Sonnet, the run its own agent) | T-372 | its round folder, scripts and checks |

- **Shared files.** T-369 and T-370 both add to `RenderSystem.cs`, the room script, `RoomSpec.cs` and
  `RoomStages.cs`, only adding, so a conflict keeps both sides. Whoever lands second re-saves
  `samples/stone-room.carve` from the merged script with scenario-room.
- **Registration files** (`CarveServer.AddTools`, `HelpTool.Entries`, `guide/tools.md`, `EveryToolStage.cs`) only gain
  lines.
- **Frame reviews.** The frames of T-369 to T-372 land as goldens on the review of the agent that checks them.
  Nothing moves or sounds, so there is no real-time pass.
- **Scheduling.** M-38 starts after M-30 and M-11 have landed: both touch `Model.cs`, `CarveFile.cs` and
  `define_material` or `get_parts`, and both add a file version.

## Required tasks

- [ ] [T-367](../tasks/T-367-lights-and-material-alpha-in-the-core-and-the-carve-file.md) — A model keeps named point and spot lights and a material keeps an alpha mode, alpha and cutoff, through edits and undo and in a new Carve file version
- [ ] [T-368](../tasks/T-368-define-light-delete-light-and-alpha-on-define-material.md) — Agents place, name, change and remove point and spot lights with define_light and delete_light, see them in get_parts, and give a material alpha blend or mask with define_material
- [ ] [T-369](../tasks/T-369-render-draws-a-model-s-lights.md) — render takes lighting: scene, which draws the model's point and spot lights with a small ambient in place of the fixed rig, and the stone room gains a ceiling lamp and a spot on its niche
- [ ] [T-370](../tasks/T-370-render-draws-alpha-blend-and-alpha-mask.md) — render draws a blended material see-through, each part with blended faces drawn on its own so they sort back to front, and a masked material cut out at its cutoff; the stone room's window gets real glass and its niche a cut-out grille
- [ ] [T-371](../tasks/T-371-an-environment-for-render.md) — render takes an environment, a named sky (default, studio, dusk) or one given by its colours and sun, that lights the model and that polished and metal surfaces reflect; the stone room's floor is polished
- [ ] [T-372](../tasks/T-372-lights-and-alpha-in-the-exported-glb-and-render-glb-reads-them.md) — export writes the model's lights as KHR_lights_punctual and its materials' alphaMode and alphaCutoff, and render_glb reads them back from the file and takes lighting and environment, so it agrees with render
- [ ] [T-373](../tasks/T-373-light-and-glass-acceptance-run.md) — A fresh agent lights a plain room, glazes its window with alpha blend, cuts out its vent with alpha mask and exports it, with carve's tools alone

## Retrospective
