---
description: >-
  The glTF loader reads KHR_lights_punctual, so a model file's point and spot lights reach the game.
---
# gltf-lights-punctual — Point and spot lights from a .glb

**Status:** pre-draft

**Type:** feature

**First hit:** 2026-12-18, M-38 planning

**Blocks:** M-38 (T-372): a game sees the lights Carve exports

**Issue:** —

## What it blocks

A model tool exports a room with a lamp and a spot as glTF `KHR_lights_punctual`, the standard extension for
punctual lights. The engine loads the file with no warning but drops the lights, so a game shows the room unlit
by them, and a preview drawn through the engine's loader cannot show them either.

## Checked

- Empyrean 0.129.0 and 0.140.0 package docs: no doc of any package names `KHR_lights_punctual`; no parsed type
  carries a light (`arcodiant.empyrean.geometry/<v>/docs/api/` lists `ParsedModel`, `ParsedPart`, `ParsedSkin`,
  `ParsedMorphTargets`, and no light). The runtime has `PointLight` and `SpotLight` components (Graphics 0.129.0,
  `api/PointLight.md`, `api/SpotLight.md`), so only the loader is missing.
- Probe, 2026-12-18 (`artifacts/probes/m38/`, Geometry 0.129.0, SharpGLTF.Toolkit 1.0.7): a `.glb` with a point
  light on a child node of a mesh node and a spot light on a root node, loaded through `IModelGeometryLoader.Load`
  (default and `SplitParts`) and `Parse`: no exception, `Warnings` empty, and neither light node appears in
  `Parts` or the skeleton (meshless leaf nodes are dropped, as in need 11).

## Missing

The loader reads `KHR_lights_punctual` (type, colour, intensity in candela, range, spot cone angles) and the
light's node transform, and gives a game what it needs to spawn `PointLight` and `SpotLight` entities, for
example a light list on the parsed model, or light entities in a `ModelParts` spawn.

## Interim

M-38 (T-372): Carve writes the extension for any consumer, and its own `render_glb` reads the lights from the
`.glb`'s JSON chunk itself, marked `// Interim until engine need gltf-lights-punctual, not filed`.
