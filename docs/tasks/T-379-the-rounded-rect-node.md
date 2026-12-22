---
description: >-
  A rounded_rect node draws a stroked or filled rounded rectangle, turned about its centre, with the bezel sample
---
# T-379 — The rounded_rect node

**Status:** Done

**Pri:** P1

**Milestone:** M-48

**Batch:** — (standalone)

**Depends on:** T-376

**Verify:** patina-unit, graphs-unit

## Goal

A `rounded_rect` node draws a screen bezel, a key cap or a panel from its centre, size and corner radius, stroked or
filled and turned. The bezel sample shows it.

## Scope

- **`RoundedRectNode.cs`** in `src/Patina.Graphs/Nodes/Drawing/`, grey output, no inputs. It takes T-376's shared
  `rect`, `width` and `fill`, and also:
  - `centre`: `Floats` of 2, UV.
  - `size`: `Floats` of 2, each 0..1, the full width and height.
  - `radius`: 0..0.5, held to half the shorter side.
  - `rotation`: degrees, turning the rectangle about its own `centre`, not `rect`'s centre. Say so in the
    description.

  The corners are quarter arcs from T-376's ellipse-arc flattening. Radius 0 gives a sharp rectangle. Register it in
  `NodeRegistry`.
- **Tests** in `tests/Patina.Graphs.Tests/RoundedRectNodeTests.cs`:
  - A filled one against texels worked from the rounded-box distance.
  - Radius 0 equal to `path`'s `M L L L Z` of the same rectangle.
  - Rotation 90 of a non-square one equal to its size swapped.
  - A radius past half the side held there.
  - Clipping by `rect`.
  - Tile and size invariance (T-376's rule).
  - Broken copies: rotation about the image centre, the radius doubled. Each must fail.
  - Every fault.
- **The sample `samples/graphs/bezel.texgraph`**, at 512, as agreed in M-48's sketch:
  - A stroked bezel, radius 0.06, width 0.01.
  - A row of tick marks drawn by one `path` of M/L pairs.
  - Four filled keys. One is turned 8 degrees and crosses its `rect`'s bottom edge, and is clipped there.
  - PNGs by `tools/Patina.SampleGraphs`. Show the base colour to the person and have it agreed before it is
    committed.
- **The catalogue:** description, worked example, index entry, within the limits T-376 left.
- **Docs:** `guide/patina/nodes.md` and `guide/patina/samples.md`.

## Notes

- Uses T-376's frame, coverage and flattening unchanged.
- Runs beside T-377 and T-378 and only adds to their shared files, so settle a conflict by keeping both sides. Do not
  edit `CLAUDE.md`. List what it should gain in As built, for T-380.
- A Sonnet member is enough.

### As built

Built by one agent on Claude Sonnet 5.5; the frame review was on Sonnet (no defects found).

- `RoundedRectNode` (`src/Patina.Graphs/Nodes/`): shared parameters plus `centre`, `size`, `radius` (held to half the shorter side), `rotation` about its own centre. The outline is one closed polyline, corners by `Flattening.Arc`; radius 0 emits the four corners alone, so it equals `path`'s `M L L L Z` byte for byte. Registered in `NodeRegistry`.
- **Core edit (one, additive).** `DrawingCore.Evaluate` has `turnsAboutRect = true`; the node passes false and turns its own mark. I first found that 0.25-texel chords left stroked corners 48 levels off between 512 and 2048 (a chord lies inside the arc, so edges are biased) and added a finer tolerance of my own; T-378 then landed `Flattening.Tolerance = 1/256`, so I dropped mine, rebased and use the default (the bezel PNG changed by at most 1 level, so the person's approval stands). The size test holds at that default.
- Sample `bezel.texgraph` (512): base colour only. The person approved its PNG (round 1, 2026-12-22).
- Catalogue description, worked example (`WorkedRoundedRect`), `guide/patina/nodes.md`, `guide/patina/samples.md`. Index is generated from the registry.
- Tests `RoundedRectNodeTests`: rounded-box distance texels, radius 0 vs path (3 fill modes), rotation 90 vs swapped size, radius held, clip, tile/cap invariance, 2048 vs 512 within 4 levels (stroke, fill, turned, clipped, and the sample), broken copies (about image centre, radius doubled), every fault, sample PNG and clipped key.
- For T-380's `CLAUDE.md`: `rounded_rect` in the drawing nodes list; rotation about own centre; `Flattening.Tolerance` 1/256 and why.
- The bezel is committed in the format's own byte order (`--canonical` on that file only); `GraphFaultTests`' type list gained `rounded_rect`.
- Rebased again onto T-377: one conflict (`NodeCatalogue.cs`, kept T-377's `path` description and example plus `rounded_rect`'s); `verify` passed with no fix-up, the bezel PNG untouched. Done by Claude Sonnet 5.5.
