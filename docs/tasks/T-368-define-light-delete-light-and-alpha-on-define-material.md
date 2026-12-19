---
description: >-
  Agents place, name, change and remove point and spot lights with define_light and delete_light, see them in get_parts, and give a material alpha blend or mask with define_material
---
# T-368 — define_light, delete_light and alpha on define_material

**Status:** Open

**Pri:** P1

**Milestone:** M-38

**Batch:** — (standalone)

**Depends on:** T-367

**Verify:** server-unit, scenario-replay

## Goal

An agent places a named point or spot light, changes it, removes it and reads it back, and gives a material alpha blend
or alpha mask, all through carve's MCP tools, journalled, undoable and replayed by a script.

## Scope

- **`define_light`** (`src/Carve.Server/LightTools.cs`, built by `MeshToolSupport.Create`, so it is journalled):
  `name`, `kind` (`point` | `spot`), `position` [x, y, z], `direction` [x, y, z] (spot, required), `target`
  [x, y, z] (spot, instead of `direction`: the light points from its position at that point, both in the parent's
  space; exactly one of the two), `colour` (default `#FFFFFF`), `intensity` (candela, required), `range` (optional),
  `inner_angle` and `outer_angle` (spot, degrees, half-angles, defaults 30 and 45), `parent` (a part). Adds a light or
  replaces one by name. The answer: the light as stored and its world position (and direction), and the count of
  lights against 16.
- **`delete_light`**: `name`; refuses an unknown name with the names there are.
- **`get_parts`** lists the model's lights after the parts (name, kind, parent, world position, direction for a
  spot), and a model with lights and no part tree still lists them. M-11's T-339 has edited `get_parts` before this:
  keep its output.
- **`define_material`** takes `alpha_mode` (`opaque` | `blend` | `mask`), `alpha` and `alpha_cutoff`, with T-367's
  problems as refusals naming the argument; `get_mesh`'s material listing shows them when not the default.
- **Descriptions under the cut.** `define_material`'s description was 3,678 of 3,686 characters at planning (the
  published carve, 2026-12-18; re-measure on `main`, and M-30 may have changed it): move existing text into its
  `Reference` (served by `help`) to make room, and keep `HelpToolTests` green. The new tools' descriptions each give
  one worked example, and their `Reference` holds the rest (units, the 16 limit, how a parent places a light, that
  the default `render` does not draw lights, `lighting: "scene"` does, from T-369).
- **Scripts.** `define_light` and `delete_light` are model-changing: add them to `EveryToolStage.ModelChanging` and
  call them there (scenario-replay: script exported, replayed, A and B byte-equal). Inside a part function body,
  `define_light` is refused (`ScriptPlacements.RefusedInBody`): a light is placed at top level with a `parent`, so an
  instanced part never multiplies a light. A `run_script` re-run must keep a light it made as any statement's result
  is kept (check the room scenario's re-run stage still passes with lights, after T-369 adds them).
- **Docs.** `guide/tools.md` gains the two rows (QuickReferenceTests); `guide/parts.md` gains a *Lights* section;
  `guide/materials.md` an *Alpha* section; `HelpTool.Entries` the two tools.
- **Tests** (`tests/Carve.Server.Tests/LightToolsTests.cs`, `MaterialAlphaToolTests.cs`, `unit`, on `ToolHarness`):
  every worked example run as written; every refusal; replace by name; undo; `get_parts` output; save and `open`
  round trip through the tools; a script with lights exported by `save_script` and run back to the same file.

## Notes

- Concrete work on T-367's types (Sonnet), but keep the description budget in mind: measure each description after
  every sentence added.
- Content: the tools' worked examples (a lamp in a small room, a spot aimed by `target`, a glass material with
  `alpha_mode: "blend"`, a grille with `mask`). The stone room's own lights and glass are added by T-369 and T-370,
  which draw them; this task does not edit `samples/stone-room.*`.
- The default `render` does not draw a model's lights (the person, 2026-12-18): until T-369 lands, the answer says
  nothing about drawing. T-369 adds the line to render's answer.
- Owns `LightTools.cs`, `MaterialTools.cs`, `GetPartsTool`'s light listing, `guide/parts.md`, `guide/materials.md`.
  Shared registration files (`CarveServer.AddTools`, `HelpTool.Entries`, `guide/tools.md`, `EveryToolStage.cs`) only
  gain lines: a conflict keeps both sides.
