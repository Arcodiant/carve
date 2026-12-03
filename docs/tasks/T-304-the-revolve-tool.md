---
description: >-
  A profile turned about an axis into a closed, outward-wound mesh with UVs in metres, as a tool and a script statement
---
# T-304 — The revolve tool

**Status:** Open

**Pri:** P2

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** T-286

**Verify:** core-unit, server-unit, scenario-shapes, scenario-replay

## Goal

One call turns a profile about an axis into a round piece (a barrel, a column, a vase, a bottle, a wheel, a limb),
wound outward, or inward with an `interior` mesh, with its UVs in metres, so no agent or scenario builds a lathe ring
by ring by hand.

## Scope

- **Core** `src/Carve.Core/Revolve.cs`: `Revolve.Build(profile, segments, inward)`.
  - The profile is points `[r, y]`, r >= 0, turned about +y through 360 degrees in `segments` steps (3 to 256,
    default 16).
  - A point with r = 0 is on the axis: the faces meeting it are triangles (a cone's tip, a closed bottom), with no
    zero-length edges. A profile whose ends are both off the axis is open there and is capped with one flat face at
    each end, so the mesh is always closed.
  - Outward, or `inward` with the `interior` flag (T-283), as `prism` and `sweep`. `check` is silent.
- **Refusals**, each naming its argument: fewer than 2 profile points; a negative r; repeated consecutive points; a
  profile that crosses itself; more than 1,024 points; `segments` out of range.
- **UVs in metres**, never mirrored: u = distance round the circumference at the largest r, v = distance along the
  profile. Seam at angle 0. Caps as `prism`'s caps.
- **Tool** `revolve {name, profile, segments?, inward?, verbosity?}` in `src/Carve.Server/RevolveTool.cs`, built at the
  origin, conventions as `wall`, `prism` and `sweep`; a script statement like them.
- **Docs**: a section in [guide/meshes-colours-and-surfaces.md](../../guide/meshes-colours-and-surfaces.md) beside
  `sweep`, a row in [guide/tools.md](../../guide/tools.md).
- **Replay**: `EveryToolStage` calls `revolve`.
- **Content**: `scenarios/Carve.Scenario.Shapes/RevolveStage.cs`, one line in `ShapesStages.cs`.
  - A barrel: a bulging profile, open at both ends, so it is capped.
  - A vase: from the axis at the bottom, out and back in to an open neck, capped at the neck.
  - Each shaded from the front, the back left and above, in the wireframe and in the checker look, with a break
    `revolve-flipped-ring` (one segment's corner order reversed).

## Notes

- From the discussion of 2026-12-02 comparing Carve with Forma's `revolve`. The tracker shows the need: the gardener's
  body is octagonal lathes built by hand in `GardenerSpec`, B-5 (leg faces wound inside out) is suspected to be one
  lathe ring wound the wrong way, and T-84 was a fault in one lathe segment.
- Decided by the person in that discussion: no milestone; it waits for M-43's generators so it shares their
  conventions.
- Left out: a partial turn (less than 360 degrees), an axis other than +y (turn the result with `rotate`), and
  Forma's `loft`.
- Defaults open to loosening: the segment range and the point cap. Anything this does not settle goes back to the
  person.
