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

### As built

- **Sizes.** `render` (every look, `uvs` too) and `render_glb` take `size`
  256, 512, 1024, 2048 or 4096: a fixed list of powers of two, not a range
  (`RenderComposition.AllSizes`; the standing `Sizes` stay 256, 512, 1024 and
  `LargeSizes` are 2048, 4096). 8192 is not offered.
- **How a large frame is drawn.** Each size has its own 4x MSAA targets and
  every composed stage draws on every frame, so the large sizes are not
  composed for the process's life (4096 alone is about 900 MB of targets).
  `RenderSystem.Render` calls `RenderComposition.Hold(size)`, which adds the
  large size to what `Compose` declares, and rebuilds the pipeline
  (`IOffscreenRenderer.Rebuild`); after the frame is read, `LetLargeGo`
  calls `Release` (the three targets destroyed through the new
  `OffscreenTarget.Destroy`) and rebuilds again. So a large render costs two
  rebuilds and nothing for later renders; a standing-size render never
  rebuilds. The cameras of all five sizes are made once; a tagged camera no
  stage names draws nothing (engine `RenderTag` docs). `_composed` is reset
  after each rebuild so an overlay (labels, bones, tile captions) draws a
  composing frame first, as on the first render. Graph and layer bakes are
  sized by their own `size`, not the frame's, so nothing there changed.
- **`output`** (named `output`, since `render_glb` already has `path` for
  its input): a `.png` path resolved by `ToolPaths.Resolve` as `export`'s and
  `bake`'s are (relative to the tool folder, missing folders made, a file
  replaced, written through a temp file by `ToolPaths.Write`). Its errors
  read `output: "shot.jpg" ends in ".jpg"; render writes .png files, ...`;
  a failed write is `render: could not write <path>: <message>`.
- **The inline rule (decided here).** Above 1024, `output` is required
  (`size: 2048 is above 1024, the largest render answers inline; give
  output, a .png path, ...`, worded after patina's swatch cap), and the
  answer's image is the frame scaled down by size / 1024 (each pixel the
  rounded mean of a 2x2 or 4x4 block of sRGB bytes, `RenderOutput.Shrink`).
  At 1024 or less with `output`, the file is byte for byte the PNG the
  answer shows. The caption gains a last line `written WxH: <name> to
  <absolute path>[ (replaced)][; shown here scaled down to WxH]`.
- **Sheets and comparisons** take tiles of at most 2048
  (`RenderOutput.MaxTile`): six tiles at 2048 are 6146 x 4098; `views` or
  `compare` at 4096 is refused naming the argument. A sheet at 2048 is shown
  halved (two tiles: 4098 x 2048 shown 2049 x 1024).
- **What later tasks call.** `RenderOutput.SizeProblem`, `TileProblem`,
  `Resolve` and `Answer(tool, rgba, width, height, size, output, caption)`
  are the one path for a tool answering a frame; a new render-like tool
  should use them. `RenderComposition.Hold`/`Release` with a rebuild is how
  any other on-demand target size would be composed.
- **Docs.** render's description (held under the 3,686-character cap: the bake
  sentence was shortened, its full form stays in `help`), `Reference`
  (sizes, output, the caption line, errors; "No file is written" became
  "unless 'output' names one"), render_glb's description,
  `guide/asking-the-mesh.md` (a bullet on size and output),
  `guide/characters.md` (render_glb's size and output), `guide/tools.md`
  (`output` on both rows), and CLAUDE.md's scenario-cube row.
- **Tests.** `RenderOutputTests` (unit): every size and output refusal on
  both tools before the engine and with no file written, the schemas, the
  scale-down worked by hand (2x2, an edge block, 4x4), the file and caption
  at 512 and at 2048, a sheet's halving, a failed write. `RenderLargeTests`
  (regression, real server): 2048 and 4096 written at full size with the
  inline copy equal to the file scaled down and within 1 % of the native
  1024 frame; standing renders byte-equal before and after a large one,
  labels included; 512 with output equal to the plain render; a 2048 sheet
  and a 4096 uvs layout; render_glb at 2048 against render at 2048.
  scenario-cube: the front at 2048 and 4096 written into the run folder's
  `large/`, the file's PNG header read for its size, the 1024 copy checked
  as the 512 frame is, and the refusal of 2048 without output.
- **Not done.** No anti-aliasing or supersample option (the Notes' idea):
  the large frames keep the standing sizes' 4x MSAA. Labels, bone lines and
  tile captions keep their pixel size, so they are small on a 4096 frame.
