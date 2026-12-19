---
description: >-
  One unwrap-style pack of several meshes' islands into a shared UV tile, keeping seams, parts and deliberate sharing
---
# M-44 — UV islands packed across meshes

**Status:** Planned

**Depends on:** M-6, M-9

**One-liner:** *One unwrap-style pack of several meshes' islands into a shared UV tile, keeping seams, parts and deliberate sharing*

## What this milestone delivers

[M-6](M-6-uvs.md)'s `unwrap` packs one mesh's islands. Parts that share one baked texture (a monitor housing, a
keyboard deck and a cassette door) need their islands packed together, while each stays its own mesh and can still be
edited on its own.

- Pack the existing islands of the selected meshes into one UV tile, at a chosen resolution and pixel gutter, with
  consistent texel density.
- Seams are kept as marked. A caller can name islands or instances that are meant to share UVs, and they stay
  shared.
- The result reports occupancy, accidental overlaps and any islands that do not fit. On a failure the previous UVs
  are left as they were.

Content: three parts packed into one tile, which keep their own meshes and show the same checker scale in `render`
and in the exported `.glb`.

## Why

From the VT-82 terminal build's feature request, filed as
[carve#2](https://github.com/Arcodiant/carve/issues/2) (2026-12-18). Without this, parts that share a texture are
packed by hand with `project_uvs` `into` rectangles.

## Open at planning

- How a caller names islands or instances that share UVs on purpose.
- Whether the pack keeps each mesh's existing island scale or evens out texel density across meshes, and which is
  the default.
- How this interacts with part instances (M-9) and `uv_offset` (M-36).

**Decided at planning (2026-12-18).** Each decision was put to the person with a recommendation, and the person chose
every recommended option:

- **A new tool, `pack_uvs`**, not a mode of `unwrap`. It moves existing islands and never re-flattens:
  `pack_uvs {meshes, size, gutter, into, density, rotate, share}`.
- **Naming a share.** `share` is a list of groups, each a list of `{mesh, face}`, one face per island. A group is moved,
  scaled and turned as one block, so its stack is kept and never reported as an overlap. Instances share by
  construction: a mesh is packed once.
- **Density.** `even` is the default: each island is scaled to its real 3D size, so there is one texels-per-metre
  across all meshes. `keep` keeps each island's current relative scale. A number fixes the density in texels per
  metre; islands that do not fit are then reported, and nothing changes.
- **`uv_offset` (M-36).** A part with a fractional offset on a packed mesh is refused by name. A whole-unit offset is
  allowed. `check` does not warn of a fractional offset set later.
- **Input.** A face with no UVs is refused by name ("unwrap or project_uvs first"). A tiling mesh (wall, prism, sweep)
  is accepted, and its tiling mark is cleared.
- **Islands** are UV-connected: faces joined across an edge whose two ends have the same UVs in both faces. Quarter
  turns are allowed by default, and `rotate: false` keeps every orientation. An island is never mirrored.
- **Defaults**: size 1024 texels, gutter 4 px, a skyline bottom-left packer, island rects snapped to whole texels, and
  `into` [0, 0, 1, 1].
- **Seeing the tile.** `render` mode `uvs` takes `meshes: [...]`. Each mesh is drawn in its own tint, with a legend,
  and overlaps between meshes are hatched. It is documented in the schema text and `help`, because `render`'s
  description had 77 characters left (3,609 of 3,686, measured at planning).
- **Intended overlap inside one mesh.** `check` warns of it as today. Shares are call arguments, not stored, so there
  is no new Carve file version.
- **The checker in the `.glb`** comes from a committed `samples/textures/checker.png`, equal to the checker look's
  texture, bound in a material. `render` and `render_glb` are compared under D-6's rule.
- **The door's density.** The 0.16 m door is under one checker cell (planning probe: about 1.21 m² of surface, a cell
  about 0.17 m), so cell size is measured in pixels on the housing and the deck, and the door's density by numbers.
- **The frames live in a new scenario, `scenario-pack`.**
- **An acceptance round** closes the milestone: a fresh agent on Sonnet 5.5, with a planted accidental overlap.

Agreed sketch (the content):

```
FRONT (+z toward you)              SIDE (from +x)
     +-----------------+                +--------+
     |                 |                |housing |
     |    housing      |                |        |
     |  0.40 x 0.35    |                |        |
     |          [door_b]  y.14          |        |+
     |          [door_a]  y.08     +----+--------+-+
  +--+-----------------+--+        |   deck        |
  |        deck  0.50     |        +---------------+
  +-----------------------+        z -0.30      +0.20
deck x+-0.25 y0..0.05 z-0.10..0.20
housing x+-0.20 y0.05..0.40 z-0.30..0.05
door 0.16x0.04x0.02 at x0.02..0.18; door_b = instance_of door_a (shares its UVs)
share: the deck's two end faces stacked
```

The frames, at 512:

1. Before: checker look, three-quarter front.
2. Before: uvs look with `meshes` all three, the overlaps hatched.
3. After: checker look, three-quarter front.
4. After: checker look, back left.
5. After: uvs look of the tile with its legend, also at 256 and 1024.
6. The doors, close.
7. `render`, shaded with the checker material, from the front.
8. `render_glb`, the same view, compared with frame 7 under D-6's rule.
9. `render_glb`, back left.
10. After the refused not-fitted call: byte-equal to frame 3.
11. After `undo`: byte-equal to frame 1.

Order:

| Wave | Tasks | Why |
|---|---|---|
| 1 | T-349 (Core pack), T-350 (checker PNG), T-351 (multi-mesh uvs look) | Side by side, in separate files. `guide/uvs.md` is only added to. |
| 2 | T-352 (`pack_uvs` tool) | Needs T-349's API and refusal texts. |
| 3 | T-353 (scenario-pack build), T-355 (acceptance round) | T-353 needs T-350 and T-352. T-355 needs T-351 and T-352. `tests.json` and `Carve.slnx` are only added to. |
| 4 | T-354 (scenario-pack frames) | Needs T-353's stages and T-351's look. |

No sound, motion or feel is added, so no listening or real-time pass is planned. The new frames land on the person's
approval of T-354's frame set. No engine need was found. `KHR_texture_transform` is already engine need 9, and a
fractional `uv_offset` is refused rather than exported.

## Required tasks

- [ ] [T-349](../tasks/T-349-uv-islands-packed-across-meshes-in-the-core.md) — Carve.Core packs the existing UV islands of several meshes into one tile at a size and pixel gutter, evening texel density, keeping share groups stacked, reporting occupancy, input overlaps and islands that do not fit
- [ ] [T-350](../tasks/T-350-a-checker-png-equal-to-the-checker-look.md) — samples/textures/checker.png is the checker look's own texture (256 px, 8 cells), made by the sample-texture tool and held equal to it by a test, so a material can show the checker in an exported .glb
- [ ] [T-351](../tasks/T-351-the-uvs-look-draws-several-meshes-in-one-tile.md) — render mode 'uvs' takes meshes: [...] and draws every listed mesh's islands in one tile, each mesh in its own tint with a legend, overlaps between meshes hatched
- [ ] [T-352](../tasks/T-352-the-pack-uvs-tool.md) — pack_uvs packs the islands of several meshes into one shared UV tile (size, gutter, density, share, rotate) in one undo step, refusing unmapped faces and fractional uv_offsets and changing nothing on a failure
- [ ] [T-353](../tasks/T-353-scenario-pack-the-terminal-packed-through-the-tools.md) — scenario-pack builds the terminal (housing, deck, two instanced cassette doors) through the tools, packs it into one tile with pack_uvs, checks density, shares, instances, refusals and undo by numbers, and saves and exports it
- [ ] [T-354](../tasks/T-354-scenario-pack-frames.md) — scenario-pack's eleven frames of the terminal before and after the pack, in the checker and uvs looks and through render_glb, each probe worked from the geometry, with breaks that fail them
- [ ] [T-355](../tasks/T-355-uv-packing-acceptance-run.md) — A fresh agent gives three separately unwrapped meshes one shared UV tile at even density with pack_uvs, keeping a named share and finding a planted accidental overlap

## Retrospective
