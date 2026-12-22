---
description: >-
  samples/textures/checker.png is the checker look's own texture (256 px, 8 cells), made by the sample-texture tool and held equal to it by a test, so a material can show the checker in an exported .glb
---
# T-350 — A checker PNG equal to the checker look

**Status:** Done

**Pri:** P1

**Milestone:** M-44

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit, server-unit

## Goal

A committed PNG holds the same checker that `render`'s `checker` look draws, so a material can bind it as a base
colour. A model then shows the same cells in the exported `.glb`, through `render_glb`, as it does in the look.

## Scope

- **`samples/textures/checker.png`**: 256 x 256 RGBA8 (or RGB8), sRGB, 8 x 8 cells of 32 px, written by
  `tools/Carve.SampleTextures` beside the barrel's textures. The cell colours follow the rule in
  `src/Carve.Server/CheckerTexture.cs`: column hues red to violet, the odd cells at 0.55 per channel, white at
  (0, 0). The tool is engine-free and cannot reference `Carve.Server`, so it carries the rule itself.
- **A test** in `tests/Carve.Server.Tests` (unit tier) decodes the committed PNG with `Patina.Graphs`' `PngReader`
  (T-240) and holds every pixel equal to `CheckerTexture.Pixels`. `SampleTexturesTests` holds the file equal to the
  tool's output, as it does for the other textures.
- **Docs**: the `guide/uvs.md` section on the checker look gains one sentence naming the sample PNG, for binding it in
  a material (`define_material`'s base colour) to see the checker in an export.

## Notes

- Decided at M-44's planning (2026-12-18), by the person: the `.glb` shows the checker through a committed PNG bound
  in a material, not through a new `render_glb` look.
- Small and mechanical: Sonnet, one agent.
- Shared files: `guide/uvs.md` is also edited by T-351 and T-352. Each only adds; a conflict is settled by keeping
  both sides.
- `define_material`'s description is at 3,678 of 3,686 characters. Do not add to it.

### As built

Ran on Sonnet 5.5. `tools/Carve.SampleTextures/TextureSet.cs` gains `checker.png` (the rule carried as `CheckerHues` and `Checker()`, with its own `CheckerCell` = `Size / 8` as the cell size); `SampleTexturesTests` therefore holds it equal to the tool's output with no change. `tests/Carve.Server.Tests/CheckerPngTests.cs` decodes it with `PngReader` and holds every pixel equal to `CheckerTexture.Pixels`. `guide/uvs.md` names the PNG in the checker look's bullet. `CheckerTexture.cs` and `define_material`'s description are unchanged.
