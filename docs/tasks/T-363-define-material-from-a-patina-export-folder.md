---
description: >-
  define_material takes from, a patina export folder, and fills every slot and the repeat from it in one call; a graph slot's repeat reaches a world projection
---
# T-363 — define_material from a patina export folder

**Status:** Open

**Pri:** P1

**Milestone:** M-37

**Batch:** — (standalone)

**Depends on:** T-360, T-361, T-362

**Verify:** core-unit, server-unit, scenario-replay

## Goal

One call makes a material from what patina exported: `define_material {"name": "stone", "from": "textures/stone"}`
fills every slot and the repeat from the folder. A material whose slots name a graph directly (M-29) gets its repeat from
that graph, so a world projection maps it at the graph's size with no export at all.

## Scope

- **from.** `define_material` takes `from`: a folder, resolved as a texture path is (relative to carve's working folder,
  or absolute). It reads `material.json` (T-361's format) and fills each slot it names with the PNG beside it, and
  `repeat` from it. A folder with no `material.json` fills slots by the role file names patina writes (`base_colour.png`,
  `normal.png`, `roughness.png` as `metallic_roughness_texture`, `occlusion.png`) and leaves repeat unset. Fields given
  beside `from` win over it, slot by slot and for repeat. Refused, naming the argument and changing nothing: not a folder;
  no PNG of a role and no `material.json`; a json that is not T-361's shape (named key); a PNG it names missing or bad
  (the existing slot errors). The result is define_material's as now, each slot an ordinary `{path, width, height}`, so
  the saved file is exactly what naming the slots by hand would save.
- **A graph slot's repeat.** The repeat a world projection uses for a face (`T-362`'s lookup; keep it in one place,
  `MaterialRepeat` or wherever T-362's As built says) becomes: the material's own `repeat`; else, if its
  `base_colour_texture` is a graph output, that graph's top-level `repeat`, read when projected (graphs are read live, as
  render reads them); else 1 m. `project_uvs world`'s `repeats` result names where each came from
  (`"material"`, `"graph"`, `"default"`).
- **Journal and replay.** `from` is a path: it must be journalled and replayed as the other path arguments are (relative
  to a script in a subfolder; D-8's rule, the replay scenario's `NumbersPathsStage`). Read how the journal records file
  paths in a string argument before writing; if it records them only in object arguments (M-30's note), extend it the
  smallest way that keeps the existing scripts byte for byte.
- **The sample.** Switch `samples/stone-corner.carvescript`'s two materials to `from` (`samples/graphs/old-wall/` and
  `planks/`, whose `material.json` T-361 committed). `samples/stone-corner.carve` must not change by a byte: that is this
  task's proof that `from` equals the slots by hand. Only this task edits the script in its wave.
- **Description.** define_material's free characters are in T-360's As built; add `from` there with one worked example
  (not the stone corner, and none of T-366's guarded words: `reveal`, `beam`, `old-wall`; keep "stone" out too). Re-measure.
- **Tests.** Each refusal by name; json and json-less folders; overrides; the sample's bytes; a graph-slot material's
  repeat reaching a world projection; a material repeat beating its graph's; replay with `from` from a subfolder.
- **Docs.** `guide/materials.md` (from, and where a repeat comes from), `guide/patina/outputs.md` (link to it),
  `guide/tools.md` if a help pointer changes.

## Notes

- Decided at planning (the person, 2026-12-18): a graph slot's repeat is **read live** from the graph; `from` fills
  every slot and the size in one call; explicit fields win.
- Decided by the orchestrator, a stop if wrong: the json-less fallback by role names, and taking the graph repeat from
  the base_colour slot only. If two slots name graphs with different repeats, ask before ruling.
- Runs in wave 3 beside T-364 and T-365: it owns the repeat lookup and `MaterialTools`; T-364 owns the instance path in
  `project_uvs`; T-365 only reads the sample. Keep out of each other's files; a clash that only adds keeps both sides.
- Write down in As built: the lookup's place, the journal change if any.
