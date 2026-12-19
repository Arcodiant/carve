---
description: >-
  export writes the model's lights as KHR_lights_punctual and its materials' alphaMode and alphaCutoff, and render_glb reads them back from the file and takes lighting and environment, so it agrees with render
---
# T-372 — Lights and alpha in the exported .glb, and render_glb reads them

**Status:** Open

**Pri:** P1

**Milestone:** M-38

**Batch:** — (standalone)

**Depends on:** T-371

**Verify:** server-unit, server-regression, scenario-room

## Goal

The exported `.glb` carries the model's lights and its materials' alpha in standard glTF, and `render_glb` draws them
from the file, so a lit, glazed model passes D-6's frame rule against `render`.

## Scope

- **Export** (`GlbExport`, `GlbParts`; SharpGLTF writes both natively, probed at planning: `LightBuilder.Point` and
  `LightBuilder.Spot` with `SceneBuilder.AddLight(light, node)`, and `MaterialBuilder.WithAlpha(AlphaMode.BLEND)` and
  `WithAlpha(AlphaMode.MASK, cutoff)`):
  - each light a node of its own named as the light: in `mode: scene`, a child of its parent part's node with its
    local place; in the default mode, under the scene root at its world place (`Model.LightWorld`). A spot's node is
    turned so its -Z is the direction. Intensity in candela as stored, `range` when set, cone angles in radians;
  - each material's `alphaMode`, `alphaCutoff` (mask) and the base colour factor's alpha; opaque materials written as
    today, so every existing export is byte-identical (the existing export tests hold it);
  - clips and piece exports carry no lights (say so in export's `Reference`); a skinned model's lights are nodes
    outside the skin.
- **`render_glb`** reads the lights and the alpha from the `.glb`'s JSON chunk itself (the engine's loader drops both:
  engine needs `gltf-lights-punctual` and `gltf-alpha-mode`, pre-drafts in `docs/engine-needs/`, D-1 rows 7 and 12),
  each site marked `// Interim until engine need <slug>, not filed`: the light nodes' world matrices worked from the
  node hierarchy, mapped into the drawn space with T-369's rule; each material's mode applied to the loaded submesh
  materials, and blended draws split as T-370's rule does. It takes `lighting` and `environment` as `render` does
  (T-371's parse). Its answer says the engine's own loader does not read the lights and the alpha yet.
- **D-6 in the room** (`scenarios/Carve.Scenario.Room`, its export stage): the room exported (`mode: scene`) and
  `render_glb` against `render` under D-6's frame rule at `lighting: "scene"`, `environment: "dusk"`: the cutaway from
  above, the window from outside and the niche through the grille, with the diff triptychs and a control that must
  fail (the `.glb` with its lights removed by `GlbEdit`-style rewriting).
- **`tests/Carve.RoomLoad.Tests`**: the `.glb`'s JSON has `KHR_lights_punctual` in `extensionsUsed`, the two lights
  by name, type, colour, intensity and node place (world positions within 1e-4 of `RoomSpec`'s), the glass `BLEND`
  with alpha 0.25 and the grille `MASK` 0.5; the load through `IModelGeometryLoader.Load` still has no warning (the
  probe at planning saw none).
- **Tests:** `regression` read-backs (as `UvExportTests` and `PbrReleaseTests` do) of a model with two lights and
  three alpha modes, in both export modes; `unit` tests of the JSON reading in `render_glb`.
- Docs: export's `Reference`, `render_glb`'s description and `Reference` (re-measure), `guide/materials.md` and
  `guide/parts.md` (what reaches a game, and what Empyrean reads today).

## Notes

- Concrete on decided rules (Sonnet), but the D-6 frames and their review are heavy: plan the frame comparison and
  review as a second agent.
- Decided by the person (2026-12-18): write both for any consumer and record the engine needs; `render_glb` reads
  them itself so D-6 holds. The pre-drafts were written at planning; do not file them (the person files them).
- A frame that fails D-6 is a fault in the reading, not a reason to loosen the rule: a change to the rule goes to the
  person.
