---
description: >-
  render and render_glb take sizes above 1024 and can write the frame to a PNG file instead of only returning it inline
---
# T-398 — Larger render sizes and saving renders to PNG

**Status:** In Progress

**Pri:** P2

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** server-unit, server-regression, scenario-cube

## Goal

Consumers can ask for a bigger screenshot than 1024 x 1024 and get it as a
PNG file on disk: for a promo shot, a store image, documentation or a texture
reference, which an inline 1024 image does not cover.

## Scope

- **Larger sizes.** `render` and `render_glb` today take `size` 256, 512 or
  1024 only (`AllowedValues` in
  [RenderTool.cs](../../src/Carve.Server/RenderTool.cs) and
  [RenderGlbTool.cs](../../src/Carve.Server/RenderGlbTool.cs)). Add 2048 and
  4096 (or widen to a range; settle which while doing it). Check what the
  offscreen target, the render queue and any baked-material sampling assume
  about the frame size; contact sheets (`views`) at a large tile size must
  stay within a sane total.
- **Save to PNG.** Neither tool can write to a file today: the frame is only
  returned as an inline image block. Add an optional `path` (name TBD, e.g.
  `output`) that writes the PNG there, resolved relative to the working
  directory as `export`/`bake` paths are, creating the folder if needed and
  saying in the caption where it was written and at what size.
- **Large frame plus inline.** A 4096 PNG inline is a heavy tool result for
  an agent. Decide and document the rule: e.g. above 1024 a `path` is required
  (or the inline copy is downscaled to 1024 with the file at full size).
- Update each tool's description, `help {"tool": "render"}` text and the
  errors list (bad size, unwritable path, path not ending `.png`).
- Tests: a large frame's dimensions, the written file reads back as a PNG of
  the asked size and matches the inline frame at the same size, path errors.

## Notes

- Patina's `swatch` caps at `SwatchImages.MaxSize` and points users at
  `export` for larger PNGs; keep Carve's wording consistent with it.
- Consider an anti-aliasing / supersample option alongside, since a large
  shot is usually for presentation; out of scope unless it's trivial.
