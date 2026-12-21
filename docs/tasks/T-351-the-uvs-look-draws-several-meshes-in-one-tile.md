---
description: >-
  render mode 'uvs' takes meshes: [...] and draws every listed mesh's islands in one tile, each mesh in its own tint with a legend, overlaps between meshes hatched
---
# T-351 — The uvs look draws several meshes in one tile

**Status:** In Progress

**Pri:** P1

**Milestone:** M-44

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** server-unit, server-regression, scenario-uvs

## Goal

An agent can see a shared UV tile: `render {"mode":"uvs","meshes":["housing","deck","door"]}` draws every listed
mesh's layout in one frame, tells the meshes apart, and shows where two meshes overlap.

## Scope

- **`render`, mode `uvs`**, in `src/Carve.Server/RenderTool.cs` (`RunUvs`) and the uvs-look drawing it calls:
  - a new argument `meshes`, a list of 1 to 16 mesh names, not with `mesh`;
  - unknown, repeated or empty names are refused by name;
  - every other mode refuses `meshes`.
- **The drawing**:
  - Each listed mesh fills its faces in its own tint, from a fixed palette of 8 picked with the existing look colours
    (white edges, yellow seams, the dim empty background). Names past 8 cycle the palette.
  - Edges and seams are drawn as today.
  - A strip along the bottom is the legend: each tint's swatch and the mesh's name, in the existing label font.
  - A pixel covered by faces of two or more meshes is hatched (diagonal lines in the existing highlight colour).
    Overlap within one mesh is drawn as today.
  - `labels: "faces"` labels each face `mesh:face`.
  - `image` (the picture under the layout) works as with `mesh`.
- **`mesh` alone keeps its frames byte for byte.** Every existing uvs frame (scenario-uvs, scenario-shapes,
  scenario-crate) is unchanged, held by their suites.
- **Description budget**: `render`'s description is at 3,609 of 3,686 characters (measured at planning). `meshes` is
  documented in its parameter's schema description. The full rule goes into `RenderTool.Reference` (`help
  {"tool":"render"}`), and the tool description gains at most a few words if any; re-measure it.
- **Tests**: tool tests in `tests/Carve.Server.Tests` for each refusal and for the hatched pixel count on two
  overlapping fixtures. A regression test frames a two-mesh tile at 256, 512 and 1024, its tints and hatch probed
  from the UVs (`UvLayoutPixels`' method).
- **Docs**: a paragraph in `guide/uvs.md` under the uvs look, and `render`'s row in `guide/tools.md` lists
  `meshes`.

## Notes

- Decided at M-44's planning (2026-12-18), by the person: the uvs look takes `meshes`, each mesh its own tint, with a
  legend, cross-mesh overlaps hatched.
- **Frame-heavy**: Opus to build. Plan the frame review as a second agent that opens every new frame at all three
  sizes itself. Name the tint palette and the hatch rule in As built, since T-354's probes use them.
- The legend strip must not cover the tile. Choose whether the tile shrinks or the frame grows, and put that choice
  to the person with a frame of each before landing.
- Shared files: `guide/uvs.md` (T-350, T-352) and `guide/tools.md` (T-352). Only add, and keep both sides in a
  conflict. Do not touch `RenderGlbTool.cs`.
- Pins this will likely trip: the `tools/list` digest (`PartToolsListTests` or its kin) when the schema changes, and
  `HelpToolTests`' length check. Ask before re-taking a digest, and say which schema text moved.
